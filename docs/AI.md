# How the AI works

Everything about the agents' "brains": which AI companies answer, in what order, which
models, how the prompts are written, how memory is recalled, and how to change any of it.

- Server side (C#): `src/Legatus.Server/Ai/`
- Browser side (prompts and the room engine): `src/Legatus.Server/wwwroot/js/app.js`
- Settings: the `"Ai"` section of `src/Legatus.Server/appsettings.json` (keys go in user
  secrets or environment variables, never in this file)

---

## 1. The big picture

```
 app.js builds ONE big text prompt
   (agent personality + rules + memory + files + conversation + "YOUR TURN: ...")
        │
        ▼  bridge.js  sample(prompt, {tier})  →  POST /api/ai/complete  {prompt, tier}
        │
        │  (just before: POST /api/memory/rank picks the memory closest in meaning, see §5)
        ▼  AiEndpoints.CompleteAsync  (needs sign-in, rate limit "ai" = 60/min/account)
        │
        ▼  AiGateway.StreamAsync  — tries providers in "Ai:Order"
        │     Claude → Groq → Gemini → OpenRouter   (skips any without an API key)
        │
        ▼  IAiProvider.StreamAsync  (ClaudeProvider / GroqProvider / GeminiProvider / OpenRouterProvider)
        │     HTTPS request with stream = true, reads Server-Sent Events ("data: {...}")
        │
        ▼  text pieces are streamed back to the browser as they arrive
           and every attempt (success or failure) is logged in the AiCalls table
```

The server does **not** build prompts. It only forwards the text and streams the answer.
All prompt writing happens in `app.js`. That is why you edit prompts in JavaScript.

---

## 2. Providers

| Provider | Class | Endpoint | Key setting | Free? |
|---|---|---|---|---|
| Claude (Anthropic) | `ClaudeProvider` | `https://api.anthropic.com/v1/messages` | `Ai:Claude:ApiKey` (`sk-ant-...`) | No, needs a few dollars of credit |
| Groq | `GroqProvider` | `https://api.groq.com/openai/v1/chat/completions` | `Ai:Groq:ApiKey` (`gsk_...`) | Free tier with per-minute and per-day limits |
| Gemini (Google) | `GeminiProvider` | `https://generativelanguage.googleapis.com/v1beta/models/{model}:streamGenerateContent?alt=sse` | `Ai:Gemini:ApiKey` (`AIza...`) | Free tier with limits |
| OpenRouter | `OpenRouterProvider` | `https://openrouter.ai/api/v1/chat/completions` | `Ai:OpenRouter:ApiKey` (`sk-or-...`) | Free models (`openrouter/free`) with daily limits; more with credit |

Groq and OpenRouter use the same "OpenAI-compatible" format, so their classes look almost
the same. Claude and Gemini each have their own format.

**The mic** uses Groq too: `Transcriber.cs` sends the recording to Groq's Whisper model
(`Ai:Groq:TranscribeModel`). No Groq key = no mic button.

### The OOP behind it

- `IAiProvider` (interface): `Name`, `IsConfigured`, `ModelFor(tier)`, `StreamAsync(...)`.
- `AiProviderBase` (abstract class): the shared code. It sends the request, checks the
  status code, reads the SSE stream line by line and throws `AiProviderException` on
  errors. Each subclass only fills in two `abstract` methods: `CreateRequest` (URL, headers,
  JSON body) and `ReadText` (where the text is inside one event). This is the
  **Template Method** pattern.
- `AiGateway`: gets all providers by **dependency injection** (`IEnumerable<IAiProvider>`),
  sorts them by `Ai:Order`, and tries them one by one.

### Fallback rules (`AiGateway.StreamAsync`)

1. Providers without an API key are skipped. Admin-saved keys are tried before the
   app-settings key, with the starting key rotated across requests.
2. If a key fails **before any text arrived** (wrong key, 429 rate limit, 503
   overloaded, timeout), the provider's remaining keys are tried before the next provider.
3. If a provider fails **after** some text was already shown, it stops there. Another
   company can't continue someone else's sentence.
4. Pressing **Stop** in the app cancels the request. That is not logged as a failure.
5. If every provider fails, the last error is returned and the chat shows
   "X couldn't answer: ..." with a **Retry** button.
6. Each request waits at most **2 minutes** for the provider to start answering
   (`client.Timeout` in `AiProviderBase`).

Provider keys are added one at a time in the Admin → AI keys panel. A key cannot contain
whitespace or commas. Duplicate keys are ignored by SHA-256 fingerprint; admins can
remove one key or clear all saved keys for a provider. Gemini embedding calls use the
same key list and retry another key after a provider error.

### Order

```json
"Ai": { "Order": "Claude, Groq, Gemini, OpenRouter", ... }
```

The names are matched to each provider's `Name`. Names you leave out are tried last.
Groq is before Gemini because it answers in about 1–2 seconds. On 29 Nov 2026,
`gemini-3.8-flash` kept timing out or answering `503`, which made every reply wait
2 minutes before Groq took over. Put whichever provider you trust most first.

---

## 3. Models and tiers

```json
"Ai": {
  "MaxTokens": 2048,
  "Order": "Claude, Groq, Gemini, OpenRouter",
  "EmbeddingModel": "gemini-embedding-001",
  "Claude":     { "ApiKey": "", "Model": "claude-haiku-5-5", "QuickModel": "" },
  "Gemini":     { "ApiKey": "", "Model": "gemini-3.5-flash", "QuickModel": "gemini-3.5-flash-lite" },
  "Groq":       { "ApiKey": "", "Model": "openai/gpt-oss-120b", "QuickModel": "openai/gpt-oss-20b",
                  "TranscribeModel": "whisper-large-v3-turbo" },
  "OpenRouter": { "ApiKey": "", "Model": "openrouter/free", "QuickModel": "" }
}
```

- **default tier** (`Model`): agent replies, debate turns, the debate verdict.
- **quick tier** (`QuickModel`): small background jobs, namely the Moderator choosing who
  speaks, extracting memory notes, and the rolling summary. Empty means "use `Model`".
- **MaxTokens**: the longest reply allowed. Gemini 3 and gpt-oss "think" before answering,
  and the thinking counts towards this limit. `GeminiProvider` asks for
  `thinkingLevel = "low"` so most of the limit is left for the answer.
- `openrouter/free` is a router, not one model: OpenRouter picks any free model that is
  available right now. To pin one, use an id from https://openrouter.ai/models.

**Models get retired.** If you see `404` / "model not found" in `AiCalls.ErrorText`,
look up the current names and change them in `appsettings.json`:

- Claude: https://docs.claude.com/en/docs/about-claude/models/overview
- Gemini: https://ai.google.dev/gemini-api/docs/models
- Groq: https://console.groq.com/docs/models
- OpenRouter: https://openrouter.ai/models

To test which Gemini models your key can see, open
`https://generativelanguage.googleapis.com/v1beta/models?key=YOUR_KEY` in a browser.
Don't share that URL, because it contains your key.

---

## 4. The prompts (all in `app.js`)

Line numbers are approximate. Search for the function name.

### 4.1 `agentPrompt(c, a, instruction)` (~line 597): every agent reply

One prompt is built for every single agent turn. It contains, in this order:

1. **Identity**: "You are {name}, the {role}, one member of a small council of AI agents..."
2. **Who you are**: the agent's own `instructions` (editable in **Agents → Edit**).
3. **Temperament** from `TEMPER` (gentle / direct / brutal).
4. Who else is in the chat, and the user's name.
5. **Memory** from `memoryBlock` (see §5).
6. Project name and project instructions, if the chat is in a project.
7. **Files** from `filesBlock`: project knowledge files (first 4,000 characters each)
   and files attached in the chat (up to 12,000 characters for the latest message).
8. **The conversation so far**.
9. **YOUR TURN**: the instruction for this turn (see 4.2).
10. **Rules**, the same for every agent:
    - be specific and genuinely useful (names, numbers, examples, reasons);
    - **do the task now**: produce the list, plan, code or draft in this message; don't
      describe what you would do or promise to do it later;
    - if the user repeats a request or says it missed, deliver it right away, in full;
    - **be honest**: you can't open links, browse the web, read Spotify or other accounts,
      run code or listen to audio, so never claim you did;
    - the **length rule** from `LENGTH` (see below);
    - formatting: short paragraphs, `- ` or `1.` lists, `**bold**`, code fences; no
      tables, no `#` headings, no emojis;
    - don't repeat other agents, and name them when you agree or disagree;
    - never say you are an AI model;
    - start with one hidden **meta line**:
      `@@ stance=agree|conditional|disagree|none; reply=<agent>; rel=pushes_back|builds_on|none`

The meta line is cut off by `parseMeta` (~line 625) and never shown. It powers the
"pushes back on Athena" labels and the verdict's stance chips.

**`LENGTH`** (~line 594), set per agent in **Agents → Edit → Length**:

| Setting | Rule given to the AI |
|---|---|
| brief | Concise, but never cut a deliverable (list/plan/code/draft) short |
| normal | One to three short paragraphs; deliver concrete things in full |
| detailed | Thorough: reasoning, trade-offs, specifics |

**History:** until 29 Nov 2026 these rules said "1–3 sentences" / "2–5 sentences",
"plain text", and "use a list only if asked". That made the agents describe a playlist
instead of writing one, and even pretend they had read a Spotify link. The rules above
fixed that.

### 4.2 The "YOUR TURN" instructions (`runRoom`, ~line 692; `debate`, ~line 722)

| Situation | Instruction |
|---|---|
| Moderator picked one agent | "Give them the complete answer they need right now." + the Moderator's **brief** |
| Several agents answer (Everyone mode, or the Moderator chose "all") | "Give your own angle with real substance; don't repeat others; push back by name." |
| `@Name` mention | "The user addressed you directly. Answer them." |
| `/vote` | One sentence, yes/no with the best reason |
| `/summarize` | The Moderator summarises in 3–5 sentences |
| Debate opening | Take a clear side, one solid paragraph (3–6 sentences) |
| Debate rebuttal | Answer ONE specific point another agent made, by name, 2–4 sentences |
| Debate "another round" | Sharper updated position, 3–5 sentences |

### 4.3 The Moderator's routing: `moderatorRoute` (~line 669)

In **Auto** mode, before anyone answers, the Moderator gets a quick-tier prompt with
the council list and the last 12 messages, and must return JSON:

```json
{ "route": "one" | "all" | "debate",
  "agents": ["Josh"],
  "note": "Josh takes this one — it's a build question.",
  "brief": "Write the full 12-song playlist, artist – title." }
```

- `one`: the user wants something made or answered, so the single best agent answers.
- `all`: several perspectives help (2–4 agents).
- `debate`: a real decision ("should we / which is better").
- `brief` is added to the chosen agent's instruction so they deliver the actual thing.
- If the user repeats a request or complains, it routes "one" and briefs exactly what
  to deliver.

If there's no AI key or the JSON fails, `heuristicRoute` (~line 688) picks by keywords
(e.g. "code/sql/bug" → Josh, "risk/evidence" → Andrew, "should/which/vs" → debate).

**Quick** mode forces "one". **Everyone** and **Debate** modes skip routing.

### 4.4 The debate verdict (`debate`, ~line 722)

After the openings and rebuttal rounds (`Chat settings → Rounds`), the Moderator gets
every debate turn and returns JSON: `title` (the decision in ≤ 9 words), `votes` (each
agent's stance + why), `recommendation` (2–3 sentences, next step and why) and
`summary`. That becomes the verdict card. With no AI, a generic verdict is built
from the agents' stance lines.

### 4.5 Background jobs (quick tier)

- **`extractMemory`** (~line 758): after each exchange, returns JSON with up to 2 new
  facts about the user, 2 facts for this chat, and each agent's position. Shown as
  "Memory updated · N new notes".
- **`updateSummary`** (~line 774): in Smart recall, folds older messages into the chat's
  rolling summary (4–8 sentences) once there are enough of them.

### 4.6 Demo mode

With no key at all (`/api/ai/status` says `chat:false`), `demoLine` (~line 784) gives
canned replies per agent, and routing uses `heuristicRoute`. Nothing is sent anywhere.

### 4.7 How the reply is shown

`md()` (~line 115) turns the reply into HTML: paragraphs, `-`/`1.` lists, `**bold**`,
`` `code` ``, fenced code blocks and `#` headings (shown as bold lines). Everything is
HTML-escaped first (`esc`), so a reply can't inject HTML.

---

## 5. Memory: vector recall, with keyword recall as the fallback

Memory is plain text in normal SQL tables:

| Memory | In the app | Table |
|---|---|---|
| Facts about you ("About you") | `S.aboutYou` | `AboutUserFacts` |
| Each agent's own notes | `agent.memory` | `AgentMemory` |
| Notes pinned in a chat | `chat.memory` | `ChatMemory` |
| Rolling summary of a chat | `chat.summary` | `Chats.Summary` |

Not everything fits in every prompt, so before each live reply Legatus **picks the
memory that matters for the question**. It does that in two ways:

### 5.1 Vector recall (meaning search): the normal path

The vector cache uses the existing SQL Server database; no separate vector product is
needed. SQL Server 2025+ stores embeddings in its native `VECTOR` type and ranks them with
`VECTOR_DISTANCE`. SQL Server 2016–2022 stores embeddings as JSON and the application
computes cosine distance.

1. `agentTurn` calls **`prepareRecall(c, a)`** (`app.js`) just before building the prompt.
   It collects three candidate lists: older chat messages (`older`), "About you" facts
   (`about`, only when there are more than 6) and the agent's own notes (`mine`).
2. `bridge.js` → **`window.legatusRecall(query, lists, 4)`** → `POST /api/memory/rank`
   (gives up after **6 seconds**, or at once when you press **Stop**).
3. `AiEndpoints.RankMemoryAsync` → **`EmbeddingService.RankAsync`** (`Ai/EmbeddingService.cs`):
   - each text is hashed (SHA-256). Texts not yet in the version-specific vector cache
     (`dbo.MemoryEmbeddings` on SQL Server 2025+, `dbo.MemoryEmbeddingsJson` on SQL Server
     2016–2022) are sent
     to Google's embedding model **`gemini-embedding-001`** (setting `Ai:EmbeddingModel`,
     uses the **Gemini key**), up to 100 per request, task type `RETRIEVAL_DOCUMENT`, and
     the **768-number vector** is stored under the hash. Each text is embedded **once**;
     later calls reuse the stored vector;
   - the question is embedded too (task type `RETRIEVAL_QUERY`);
   - **SQL Server 2025+ ranks them** with
     `VECTOR_DISTANCE('cosine', Embedding, CAST(@Query AS VECTOR(768)))`; on SQL Server
     2016–2022, the application ranks cached JSON vectors with cosine distance. Smaller
     distance = closer meaning;
   - the 4 closest of each list are returned (as positions), back in time order.
4. `memoryBlock` uses those notes instead of the keyword picks. The memory drawer label
   says "memory found by meaning".
5. The call is logged in `AiCalls` with `Provider = Gemini`, `Tier = embed`.

**Example (tested 30 Nov 2026):** question "what workout routine should I follow?", notes
"studies data science at UET", "lifts weights at the gym five days a week", "prefers
Punjabi music", "wants to lose 5 kg before March". Vector recall picked the gym and
weight-loss notes. They share **no words** with the question, so keyword recall would
have found nothing. The first call took about 2.7 s (embedding new notes); cached
calls took about 0.4 s.

**What is an embedding?** A list of numbers (here 768) that a model produces for a text.
Texts with a similar meaning get vectors that point in a similar direction. **Cosine
distance** = 1 − cos(angle between two vectors): 0 means same direction (same meaning),
larger means less related.

### 5.2 Keyword recall: the fallback

If vector recall can't be used, nothing breaks. `legatusRecall` returns `null` and
`memoryBlock` uses keyword recall instead. That happens when:
- there is no Gemini key (`/api/ai/status` → `"memory": false`);
- Google's embedding API fails or is slow (more than 6 s);
- script 05 has not created the appropriate vector-cache table for the SQL Server version;
- the question is empty, or the user is in Total recall (nothing needs picking).

**Keyword recall** (`toks` + `relevant` in `app.js`): split text into lowercase words, drop
common words (`STOP` list), score each memory line by how many of the question's words
it contains, keep the highest. This is what Legatus did before vector recall.

Tested: with a broken embedding model the endpoint answered `503`, the page used keyword
recall, and the agent still answered normally.

### 5.3 Smart recall vs Total recall

**Smart recall** (default, `memoryBlock`): the last **8** messages in full; the rolling
summary; up to **4** older messages closest to the question; "About you" facts (all if
≤ 6, otherwise the 4 closest + the first 2); the agent's 4 closest notes; all pinned chat
notes.

**Total recall**: the whole conversation and every note. No picking needed, so no
vector call. Better memory, more tokens.

The memory drawer (chat → **Memory**) shows which mode is on and an estimated token
count (`tokEst`, characters ÷ 4).

### 5.4 What is NOT used

No separate vector database product (Pinecone, Chroma, pgvector...), no graph database
("nodes and edges"), no RAG over files. Attached and project files are put into the
prompt directly (`filesBlock`), cut to a few thousand characters.

---

## 6. Limits, costs and what can go wrong

- **Rate limit inside Legatus:** 60 AI calls per minute per account (`"ai"` policy in
  `Program.cs`), shared by replies and the mic. Memory ranking has its own limit
  (`"recall"`, 120 per minute), so it never uses up the reply limit. More gives `429`, and the chat says "Too many requests".
- **Provider limits:** free tiers limit requests per minute/day and tokens per minute.
  When one is hit, that provider returns `429` and the gateway moves to the next one.
- **One reply can make several calls:** in Auto mode one message means 1 routing call
  (quick) + 1 memory ranking and 1 reply per agent + 1 memory extraction (quick) + sometimes 1 summary.
  A debate with 3 agents and 1 round means 3 openings + 3 rebuttals + 1 verdict.
- **Facts can be wrong.** The models answer from what they learned. Song names, numbers
  and quotes can be invented. The agents cannot look things up.
- **Images** are shown in the chat but not sent to the AI.

Check what happened:

```sql
SELECT TOP 20 CalledAt, Provider, ModelName, Tier, Succeeded, DurationMs, ErrorText
FROM Legatus.dbo.AiCalls ORDER BY CalledAt DESC;

SELECT * FROM Legatus.dbo.vw_AiUsageByDay ORDER BY CallDate DESC;
```

Common `ErrorText` values and fixes are in
[TROUBLESHOOTING.md → Agent errors](TROUBLESHOOTING.md#agent-errors-in-a-chat).

---

## 7. How to change things

| I want to... | Change this |
|---|---|
| Use a different provider first | `"Order"` in `appsettings.json`, then restart the server |
| Use a different model | `"Model"` / `"QuickModel"` in `appsettings.json`, then restart |
| Longer maximum replies | `"MaxTokens"` (e.g. 4096). Free tiers may hit token-per-minute limits sooner |
| Add or replace a key | `dotnet user-secrets set "Ai:Groq:ApiKey" "..." --project src\Legatus.Server`, then restart |
| Change one agent's personality | In the app: **Agents → Edit → Instructions / Temperament / Length** |
| Change the rules for all agents | `agentPrompt` in `app.js`, then refresh the page (Ctrl+F5) |
| Change how the Moderator routes | `moderatorRoute` in `app.js` |
| Change the verdict format | `debate` in `app.js` |
| Switch vector recall off | Set `"EmbeddingModel": ""` in `appsettings.json` (keyword recall only) |
| Use another embedding model | `"EmbeddingModel"`; it must give 768 numbers, or change `Dimensions` in `EmbeddingService.cs` **and** the vector dimensions expected by script 05, then empty the appropriate `MemoryEmbeddings` cache table |
| Add a new AI company | New class `XProvider : AiProviderBase` (copy `OpenRouterProvider.cs`), add an options property in `AiOptions.cs`, register it in `Program.cs` (`AddSingleton<IAiProvider, XProvider>()`), add its section and name to `appsettings.json` |

`app.js` and `style.css` are static files. The server serves them as they are, so after
editing them just reload the page (in the desktop app, restart it). C# and
`appsettings.json` changes need a server restart (`Ctrl+C`, then `dotnet run`).
