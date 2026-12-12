# Viva prep sheet

Twenty-five likely questions with short answers and the exact file to open. Learn the
**one-line answer** first, then the detail. Have SSMS and the code open during the viva.

**The 30-second pitch:** "Legatus is a group chat with AI agents. You ask once, a
strategist, an engineer and a skeptic answer and argue, and a Moderator gives a verdict.
The server is ASP.NET Core 10 in C#, the data is in SQL Server with 23 relational tables
(plus one version-specific vector cache for memory search),
and there's a WPF desktop app. The AI goes through an interface with four providers —
Claude, Gemini, Groq, OpenRouter — so if one fails the next one answers."

**Demo order (about 6 minutes):** sign up → type the emailed code → onboarding → ask a "should I…" question
(debate + verdict) → `@Josh` a direct question → Memory drawer → in SSMS show
`vw_ChatOverview`, the verdict query, `AiCalls` → try to delete the Moderator in SSMS
(error 50001) → desktop app: `open notepad` → Allow.

---

## OOP

**1. Where is an interface, and why did you use one?**
`IAiProvider` in `src/Legatus.Server/Ai/IAiProvider.cs`. It's the contract every AI
company's class must follow: `Name`, `IsConfigured`, `ModelFor(tier)`, `StreamAsync(...)`.
`AiGateway` only talks to `IAiProvider`, so it doesn't care which company is behind it.
New provider = new class, no change to the gateway.

**2. What is the abstract class for? Why not just the interface?**
`AiProviderBase` (`Ai/AiProviderBase.cs`). All four providers do the same steps: send
an HTTP request, check the status, read a Server-Sent Events stream line by line. That
shared code lives once in the base class. Only two steps differ, so they are `abstract`:
`CreateRequest` (URL, headers, JSON body) and `ReadText` (where the text is in each
event). This is the **Template Method** pattern. An interface can't hold that shared code
(well, not cleanly); an abstract class can.

**3. Show inheritance.**
`public sealed class ClaudeProvider : AiProviderBase` (also `GeminiProvider`,
`GroqProvider`, `OpenRouterProvider`). The constructor calls `: base(httpClientFactory, options.Value.Claude,
options.Value.MaxTokens)`. Second example: `GroqOptions : ProviderOptions` adds
`TranscribeModel` (`Ai/AiOptions.cs`).

**4. Show polymorphism.**
`AiGateway.StreamAsync`: `foreach (IAiProvider provider in _providers) await
provider.StreamAsync(...)`. One line of code; at run time it runs Claude's, Gemini's or
Groq's version, because each `override`s `CreateRequest`, `ReadText` and `Name`.
That's run-time (subtype) polymorphism through virtual dispatch.

**5. Where is encapsulation?**
- `AiProviderBase`: `_httpClientFactory` and `_options` are `private`; children only get
  `protected ApiKey` and `MaxTokens` — they can read the key but not change the options.
- `Database` (`Data/Database.cs`) hides the connection string; everyone just calls `OpenAsync()`.
- `PasswordHasher` hides salt size, iterations and format behind `Hash` and `Verify`.
- `StateRepository.Writer` is a `private sealed` nested class that hides the connection + transaction.

**6. What is dependency injection, and where?**
Objects don't create the things they need; they ask for them in the constructor and
ASP.NET Core supplies them. Registered in `Program.cs`: `AddSingleton<Database>()`,
`AddSingleton<IAiProvider, ClaudeProvider>()` (×4), `AddSingleton<AiGateway>()`,
`AddHttpClient()`, `Configure<AiOptions>(...)`. `AiGateway`'s constructor takes
`IEnumerable<IAiProvider>` and `IOptions<AiOptions>`, gets all four providers, and sorts
them by the `"Order"` setting — that is the fallback order. Benefits: loose coupling, one place to change, easy to swap/test.

**7. What are records, and why did you use them?**
`sealed record SignUpRequest(string? FullName, string? Email, string? Password)` in
`Auth/AuthEndpoints.cs`; also `SignInRequest`, `CompleteRequest` (`Ai/AiEndpoints.cs`) and
`UserRecord(int UserId, string FullName, string PasswordHash)` (`Data/UserRepository.cs`). A record is a
class for data: one line gives a constructor, read-only properties, `ToString` and
**value equality**. Perfect for request bodies and query results.

**8. Why are your classes `sealed`? Why are some `static`?**
`sealed` = nobody can inherit from it; we only allow inheritance where we designed for it
(`AiProviderBase`). `static` classes (`ApiError`, `JsonFields`, `DesktopActions`,
`AuthEndpoints`…) have no state, only helper methods, so there's nothing to create.

**9. How do errors flow? Did you make your own exception?**
Yes: `AiProviderException : Exception` with an extra `StatusCode`
(`Ai/IAiProvider.cs`). A provider throws it on a bad HTTP status; the gateway catches it
and tries the next provider; if all fail, `AiEndpoints` turns it into JSON
`{code, message}` — `429 rate_limited` or `502 ai_error` — using `ApiError.Create`.

**10. Why didn't you rewrite the JavaScript prototype in C#?**
The prototype was the finished UI. We kept `app.js` (changing only its AI prompt text and
the reply formatter) and wrote `bridge.js`
(an **adapter**) that provides exactly the three things `app.js` expects —
`localStorage['legatus.v3']`, `window.claude.use(...)`, and its forms — but backed by
our C# server. All examinable logic (OOP, SQL) is in our own files.
See [ARCHITECTURE.md §9](ARCHITECTURE.md#9-why-appjs-is-kept-and-why-bridgejs-exists).

## Database

**11. Draw your main relationships.**
`Users` 1–1 `UserSettings`; `Users` 1–N `Agents`, `Projects`, `Chats`, `AiCalls`;
`Chats` 1–N `Messages` 1–N `MessageVotes`/`MessageFiles`; `Projects` 0..1–N `Chats`.
Agents ↔ Chats is **many-to-many** through `ChatAgents` (same idea for `ProjectRoster`
and `UserDefaultRoster`). Diagram: [DATABASE.md → ER overview](DATABASE.md#er-overview).

**12. Is it normalised?**
Yes, to 3NF for the main data: every list is its own table (tools, memory notes, votes,
files, chat members) instead of comma-separated text; each fact is stored once; non-key
columns depend on the key. Two deliberate exceptions: the `Extra` JSON column for rare,
unstructured fields (guarded by `CHECK (ISJSON(Extra) = 1)`), and `Messages.AgentKey`
stored as text so history survives when an agent is deleted.

**13. What is a filtered unique index and where is it?**
`UX_Agents_OneModeratorPerUser ON Agents (UserId) WHERE IsModerator = 1`
(`database/02_tables.sql`). The index only contains Moderator rows, so "unique UserId"
means "one Moderator per user", while normal agents are unlimited. Demo: insert a second
Moderator → error **2601**. (It needs `QUOTED_IDENTIFIER ON`, which the script sets.)

**14. Explain your trigger. Why AFTER and not INSTEAD OF?**
`trg_Agents_ProtectModerator` (`database/03_triggers_procedures_views.sql`). After a
`DELETE` on `Agents`, it checks the `deleted` table: if a Moderator was deleted **and its
user still exists** (the `JOIN` to `Users`), it does `THROW 50001`, which rolls the delete
back. If the whole user is being deleted, the `Users` row is already gone, the join finds
nothing, and the cascade is allowed. **INSTEAD OF DELETE is not allowed** on a table that
is the target of an `ON DELETE CASCADE` foreign key, and `Agents` is (from `Users`).
Demo: `DELETE FROM Agents WHERE IsModerator = 1 AND UserId = 1;` → Msg 50001.

**15. Why are some foreign keys NO ACTION instead of CASCADE?**
SQL Server forbids **multiple cascade paths** to one table (error 1785). Example:
`Users → Chats → ChatAgents` and `Users → Agents → ChatAgents`. So `ChatAgents.AgentId`,
`ProjectRoster.AgentId`, `UserDefaultRoster.AgentId` and `Chats.ProjectId` are NO
ACTION. The app deletes those child rows itself first (`StateRepository.SaveAsync`).

**16. What do your stored procedures do?**
`usp_CreateUser` inserts `Users` + `UserSettings` in **one transaction** with
`XACT_ABORT ON` and returns `SCOPE_IDENTITY()`. A duplicate email gives error **2627**:
`UserRepository.CreateAsync` then replaces the name and password only if that account was
never verified **and** has no valid code (so nobody can swap the password while the real
owner is typing their code); otherwise it is `409 email_taken`. `usp_SaveEmailCode` stores a
code only if the last one is 30+ seconds old, in one locked step. `usp_LogAiCall` writes one
`AiCalls` row per AI attempt (from `AiGateway.LogAsync` and `EmbeddingService.LogAsync`).

**17. How do you prevent SQL injection?**
Every query uses **named parameters** through one helper, `Database.Command(connection,
transaction, sql, ("@UserId", 5), ...)` in `Data/Database.cs`. Values never get glued
into the SQL text. The only string-built parts in `StateRepository` are table/column
names from our own code (constants), never user input.

**18. How is a save done? What if it fails halfway?**
`StateRepository.SaveAsync` (`State/StateRepository.cs`): one **transaction**;
`sp_getapplock` (exclusive, per user) so two tabs can't save at once. Then it writes
**only what changed**: each agent, project, chat and message row has a `RowHash`
(SHA-256 of its JSON, keys sorted). Same hash → skipped; changed → `UPDATE` (a message is
deleted and re-inserted); new → `INSERT … OUTPUT INSERTED.Id`; no longer sent → `DELETE`
(children go by cascade). Agents are always updated in place, so the Moderator row is
never deleted. If any statement fails, nothing is committed — the old data stays
(atomicity). Sending one message now writes the chat row and that message, not
everything. Ids stay stable.

**19. How are passwords stored?**
Never in plain text. `PasswordHasher` (`Auth/PasswordHasher.cs`): **PBKDF2** with
SHA-256, **100,000 iterations**, a random 16-byte **salt** per user, 32-byte hash, stored
as `pbkdf2$100000$<salt>$<hash>` in `Users.PasswordHash`. Verify re-computes with the same
salt and compares with `FixedTimeEquals` (constant time, so timing reveals nothing). Plus:
`HttpOnly` cookie, and sign-up/sign-in/code checks are rate-limited to 10 per minute per IP.
The 6-digit email code is hashed the same way (`EmailCodes.CodeHash`) and allows 5 tries
in 10 minutes (`Auth/EmailVerification.cs`). An account can't sign in until its email is
verified (`Users.EmailVerifiedAt`), or it signs in with Google (`Auth/GoogleSignIn.cs`).

**20. Show a useful query with JOIN and GROUP BY.**
The view `vw_AiUsageByDay` (`03_…sql`): `AiCalls JOIN Users`, `GROUP BY Email,
CAST(CalledAt AS DATE), Provider`, with `COUNT(*)`, `SUM(CASE WHEN Succeeded = 1 …)` and
`AVG(DurationMs)`. Or the verdict query in
[DATABASE.md → Useful queries](DATABASE.md#useful-queries-for-the-viva) (query 5), which
also uses `JSON_VALUE` on the `Extra` column.

---

## AI, memory and running modes

**21. How does an agent "think"? Where is the prompt?**
`agentPrompt` in `app.js` builds one text prompt per turn: identity + the agent's own
instructions + temperament + memory + files + the conversation + "YOUR TURN" + shared
rules (do the task now, be specific, be honest that you can't browse, formatting). The
server doesn't change it. `AiGateway` sends it to the first working provider and streams
the answer back. Details: [AI.md](AI.md).

**22. How does the Moderator decide who answers?**
In Auto mode it asks a fast ("quick tier") model for JSON:
`{route: one|all|debate, agents, note, brief}`. "one" is for tasks and questions, "all" for
several perspectives, "debate" for decisions. The `brief` tells the chosen agent exactly
what to deliver. With no AI key, `heuristicRoute` picks by keywords.

**23. Do you use a vector database or embeddings for memory?**
Yes. Each memory note is turned into a 768-number embedding by Google's
`gemini-embedding-001` and cached by model and text hash. SQL Server 2025+ stores and ranks
vectors natively with `VECTOR_DISTANCE('cosine', ...)`; SQL Server 2016–2022 stores vectors
as JSON and the app ranks them with cosine distance. The four closest notes go into the
prompt. Example: "what workout routine should I follow?" finds "lifts weights at the gym"
with zero shared words. **Fallback:** if Google, the key or the table is missing, or it takes
over 6 s, the browser uses keyword recall (`relevant()`: shared-word count), so a chat never
breaks. Code: `EmbeddingService.cs`, `POST /api/memory/rank`, `prepareRecall` in `app.js`.

**23b. Why cache by hash and not store the text?**
The text already lives in the memory tables. The cache only needs "this exact text → this
vector", so the SHA-256 hash is the key: each text is embedded once, and identical notes
share a vector.

**24. What happens if an AI company is down?**
`AiGateway` tries the next provider in `Ai:Order` if the failure happens before any text
arrived. Every attempt is logged in `AiCalls` with `Succeeded`, `DurationMs`, `ErrorText`.

**25. Development vs Production mode?**
`ASPNETCORE_ENVIRONMENT`. `dotnet run` uses Development (from `launchSettings.json`):
user secrets load and, without SMTP, the email code is printed in the log. In Production
user secrets are not loaded, so settings come from environment variables
(`Ai__Groq__ApiKey`, `Email__Password`…), and sign-up refuses if email can't be sent. See
[PRODUCTION.md](PRODUCTION.md).

## Quick facts to have ready

| Fact | Value | Where |
|---|---|---|
| Tables / triggers / procs / views | 24 on SQL Server 2016+ (incl. vector cache) / 1 / 4 / 2 | `database/` |
| Vector recall | `gemini-embedding-001`, 768 dims, cosine, top 4, 6 s timeout, keyword fallback | `EmbeddingService.cs`, `05_vector_memory.sql` |
| Server address | `http://localhost:5080` | `appsettings.json` → `Urls` |
| AI fallback order | Claude → Groq → Gemini → OpenRouter | `"Order"` in `appsettings.json`, sorted in `AiGateway` |
| Tiers | `default` (replies, verdicts) / `quick` (routing, memory, summary) | `AiOptions.ModelFor` |
| Every AI call logged | `AiCalls` via `usp_LogAiCall` | `AiGateway.LogAsync` |
| Mic | Groq Whisper | `Transcriber.cs` |
| Read-aloud | browser/Windows `speechSynthesis` | `bridge.js` (`tts`) |
| Cookie | `legatus.auth`, HttpOnly, SameSite=Lax, 30 days sliding; id + email, checked against `Users` each request | `Program.cs`, `AuthEndpoints.cs` |
| Rate limit | 10 sign-up/sign-in/verify/resend per minute per IP | `Program.cs` (`"auth"`) |
| Email code | 6 digits, PBKDF2-hashed, 10 minutes, 5 tries, resend every 30 s | `EmailVerification.cs`, `EmailCodes` |
| Desktop allow-list | vscode, visualstudio, chrome, notepad, terminal, ssms, explorer, folder | `DesktopActions.cs` |

## Be honest about limitations (examiners like this)

- Password reset is available by email code; it requires SMTP configuration. Google-made
  accounts can set a password from Settings after signing in.
- Desktop control only **opens** apps from an allow-list.
- The browser still uploads the whole state on each save; only the database work is
  incremental.
- The agent "Model" and "Creativity" settings are stored but not used; all agents share
  the server's fallback chain.
- Images aren't sent to the AI or stored.
- Agents can't browse or open links, and can state wrong facts.
- Vector recall needs the Gemini key and script 05's vector cache; SQL Server 2016+ is
  supported, with native vector ranking on 2025+ and an application-side fallback on older
  supported versions.
- Email codes verify sign-up and reset passwords; a code on every sign-in (2FA) is not built.
- One of the prototype's demo chats suggests an INSTEAD OF trigger — we explain in Q14
  why the real database uses AFTER.

**What we'd do next:** sending only changed parts from the browser, per-agent model choice,
sending images to vision models, message limits per plan.
