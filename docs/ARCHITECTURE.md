# Architecture

This page explains **how Legatus works inside**: what happens when the page loads, when
you send a message, and when your data is saved — and where the OOP concepts live.

---

## 1. The idea in one paragraph

We started with a finished **prototype**: one HTML page, one CSS file and one big
JavaScript file (`app.js`) that kept everything in the browser's `localStorage` and
called a `window.claude` object for AI. Instead of rewriting it, we **kept it byte for
byte** and put a real system around it:

- a **C# server** (ASP.NET Core 10) that serves the page, handles accounts, saves data
  in **SQL Server**, and calls the AI companies;
- a tiny **glue file**, `bridge.js`, that runs *before* `app.js` and quietly connects
  the prototype's `localStorage` and `window.claude` to the server;
- a **WPF desktop app** that shows the same page in a built-in Edge browser (WebView2)
  and adds two desktop powers: the microphone and opening apps.

```
app.js (prototype) ──thinks it talks to──►  localStorage + window.claude
                                                    ▲
                                       bridge.js replaces / wraps them
                                                    ▼
                                            Legatus.Server  ──►  SQL Server
                                                    │
                                                    └──►  Claude / Gemini / Groq
```

---

## 2. The parts

| Part | Folder | Technology | Job |
|---|---|---|---|
| Web page | `src/Legatus.Server/wwwroot` | HTML, CSS, JavaScript | Everything you see and click |
| Bridge | `wwwroot/js/bridge.js` | JavaScript | Connects the page to the server |
| Server | `src/Legatus.Server` | ASP.NET Core 10 minimal APIs, cookie auth, rate limiting, `HttpClient` | Accounts, saving, AI, admin dashboard |
| Database | `database/*.sql` | SQL Server, T-SQL | 23 relational tables (24 with a vector cache on SQL Server 2016+), 1 trigger, 4 procedures, 2 views |
| Desktop | `src/Legatus.Desktop` | WPF + WebView2 | A Windows window around the page |

The server uses **raw, parameterised SQL** through `Microsoft.Data.SqlClient` (no
Entity Framework), so every query is visible and explainable in the viva. All SQL goes
through one class, `Data/Database.cs`.

---

## 3. Flow 1 — loading the page

```
Browser                          bridge.js                         Server                      SQL Server
  │  GET /                          │                                 │                              │
  │────────────────────────────────────────────────────────────────►  │ UseDefaultFiles → index.html │
  │  index.html loads style.css and ONLY bridge.js                    │                              │
  │                                 │  GET /api/state  (cookie)       │                              │
  │                                 │  GET /api/ai/status             │                              │
  │                                 │───────────────────────────────► │ StateRepository.LoadAsync    │
  │                                 │                                 │──── 15 SELECTs, one batch ──►│
  │                                 │ ◄── 200 JSON / 204 / 401 ───────│ ◄────────────────────────────│
  │                                 │ writes JSON into localStorage   │                              │
  │                                 │ sets window.claude              │                              │
  │                                 │ adds <script src="js/app.js">   │                              │
  │  app.js starts, reads localStorage['legatus.v3'] as usual          │                              │
```

Step by step:

1. `index.html` only includes `bridge.js`. It does **not** include `app.js` directly.
2. `bridge.js` asks the server two things at the same time:
   - `GET /api/state` — "who is signed in, and what is their data?"
     - **200** → signed in, here is the data. The bridge writes it into
       `localStorage['legatus.v3']` (the exact key `app.js` reads).
     - **204** → signed in, but this new account has not saved anything yet.
     - **401** → not signed in. The bridge sets `signed:false` in the local copy so
       `app.js` shows the sign-in page.
   - `GET /api/ai/status` → `{ chat, transcribe, memory }` (true/false) — are there
     API keys? This decides whether the agents are live or give demo replies, and whether
     the mic button appears.
3. The bridge defines `window.claude.use(...)` (see Flow 2).
4. Only then does it add `<script src="js/app.js">`. `app.js` starts and finds everything
   exactly where it expects it.

**On the server**, `GET /api/state` goes: cookie middleware → reads the user id from the
cookie (`ClaimsPrincipalExtensions.GetUserId`) → `StateRepository.LoadAsync(userId)` →
one SQL batch with 15 `SELECT`s, read one result set at a time with
`reader.NextResultAsync()` → rebuilds the same JSON shape `app.js` uses.

---

## 4. Flow 2 — sending a message

```
app.js            bridge.js (sample)        AiEndpoints        AiGateway            ClaudeProvider        Anthropic API
  │ askText(prompt)   │                         │                  │                      │                    │
  │──────────────────►│ POST /api/ai/complete   │                  │                      │                    │
  │                   │ {prompt, tier}          │                  │                      │                    │
  │                   │────────────────────────►│ StreamAsync ────►│ first provider       │                    │
  │                   │                         │                  │ with a key ─────────►│ POST, stream=true  │
  │                   │                         │                  │                      │───────────────────►│
  │                   │                         │                  │                      │◄── SSE "data: …" ──│
  │                   │◄── text chunks ─────────│◄── onText(text) ─│◄──── onText(text) ───│ ReadText(event)    │
  │◄─ onText(whole    │                         │                  │                      │                    │
  │   reply so far)   │                         │                  │ usp_LogAiCall ──────────────► AiCalls     │
```

1. In `app.js`, the "room engine" decides **who speaks** (`runRoom`, `moderatorRoute`,
   `debate`) and builds a big text **prompt** for each agent turn (`agentPrompt`):
   the agent's personality, the memory, project instructions, files and the conversation.
2. It calls `window.claude.use('sample')`, which the bridge answers with its `sample()`
   function. `sample()` sends `POST /api/ai/complete` with
   `{ "prompt": "...", "tier": "default" | "quick" }`.
3. `AiEndpoints.CompleteAsync` treats anything that is not `"quick"` as `"default"` and
   calls `AiGateway.StreamAsync`.
4. `AiGateway` loops over the providers **in the order set by `"Ai:Order"` in
   `appsettings.json`** (default: Claude, Groq, Gemini, OpenRouter). It skips providers
   without a key. (Full details: [AI.md](AI.md).) For each one:
   - it starts a stopwatch and calls `provider.StreamAsync(...)`;
   - on success it logs a row in `AiCalls` with `usp_LogAiCall` and stops;
   - on failure it logs the failure too, and — **only if no text was sent yet** — tries
     the next provider. If some text already reached the browser, it stops (another
     provider can't continue someone else's sentence).
5. Each provider (Claude, Groq, Gemini, OpenRouter) sends an HTTPS request with `stream = true`.
   The AI companies answer with **Server-Sent Events (SSE)**: lines like
   `data: {...json...}`. The shared base class `AiProviderBase` reads these lines and asks
   the specific provider's `ReadText(...)` to pull the new text out of each event.
6. Every piece of text is written straight to the HTTP response (`text/plain`) and
   flushed, so the browser receives it as it arrives. The browser side is a plain
   streamed text body, not SSE.
7. `bridge.js` reads the body with a stream reader and calls `onText({ text })` with the
   **whole reply so far** every time. `app.js` re-renders the bubble, so the agent "types".
8. Each agent reply starts with a hidden meta line
   (`@@ stance=agree; reply=Athena; rel=pushes_back`) which `app.js` turns into the
   "↳ pushes back on Athena" label and the verdict votes (`parseMeta`).

**Errors.** If every provider fails before any text, the server answers with JSON
`{code, message}`: `429 rate_limited` (the page shows "Too many requests…" with a Retry
button) or `502 ai_error` (the page shows "Athena couldn't answer: …" with Retry).

**Stop button.** `app.js` aborts the `fetch`. The server sees `RequestAborted`, the
provider request is cancelled, and the gateway does **not** count that as a failure.

**Tiers.** `app.js` uses the **quick** tier for small jobs (Moderator routing, memory
notes, summaries) and the **default** tier for agent replies and verdicts.
`ProviderOptions.ModelFor(tier)` picks `QuickModel` or `Model`.

**No keys?** `/api/ai/status` says `chat:false`, so `window.claude.use('sample')`
returns `null`. `app.js` then uses its own built-in demo replies (`demoLine`) and a
keyword-based router (`heuristicRoute`). No request reaches the AI endpoints.

### The mic and read-aloud

- **Mic:** `window.claude.use('dictation')` → the bridge records audio with the
  browser's `MediaRecorder`. When you click the mic again it sends the recording to
  `POST /api/ai/transcribe` (multipart, field `audio`). `Transcriber` forwards it to
  Groq's Whisper API and returns `{ text }`, which appears in the message box.
- **Read aloud ("Listen"):** `window.claude.use('tts')` → the bridge uses the
  browser's built-in `speechSynthesis` (on Windows: the voices installed in Windows).
  This never touches the server. The prototype's four voice names (buttery, airy,
  glassy, rounded) are mapped to the installed English voices with different pitch/speed.

---

## 5. Flow 3 — signing up and signing in

The sign-in and sign-up forms are drawn by `app.js`. The bridge listens for their
`submit` event in the **capture phase**, so it runs **before** `app.js`'s own handler:

1. If the form is not filled in correctly, the bridge does nothing; `app.js` shows its
   usual red errors.
2. Otherwise the bridge stops the event and calls the server:
   - Sign up → `POST /api/auth/signup {fullName, email, password}`.
     The server checks the same rules (name 2+ chars, valid email, 8+ chars, one digit),
     hashes the password with **PBKDF2** (`PasswordHasher`), calls the stored procedure
     **`usp_CreateUser`** (inserts `Users` + `UserSettings` in one transaction) — the user
     is **not verified** yet (`EmailVerifiedAt` is NULL) — and `EmailVerification` emails
     a 6-digit code. No cookie yet.
   - Sign in → `POST /api/auth/login {email, password, keepSignedIn}`.
     The server finds the user, verifies the hash, updates `LastLoginAt`, sets the cookie,
     and answers `200 {"name": "<FullName>"}`. If the email was never verified it answers
     `403 not_verified` instead and emails a new code.
3. On success the bridge lets `app.js` continue:
   - after **sign-up** (or `not_verified`), the bridge first saves and signs out any other
     account still signed in here, clears the browser's local copy, remembers the email in
     `sessionStorage`, and `app.js` shows its 6-digit code screen;
   - after **sign-in**, the bridge loads this account's data from `/api/state` and
     reloads the page into the right chat. (If the account has never saved — `204` — it
     starts from the demo data, with the account's real name from the login answer.)
4. On failure the bridge shows the server's message under the password box, for example
   "An account with this email already exists. Sign in instead."

**The code screen:** the bridge catches the click on **Verify email** (capture phase
again) and sends `POST /api/auth/verify {email, code}`. The server
(`EmailVerification.CheckCodeAsync`) compares the code with the PBKDF2 hash in
`EmailCodes` — a code lasts 10 minutes and allows 5 tries — then sets `EmailVerifiedAt`,
deletes the code and sets the cookie. Only then does the bridge reset `app.js`'s state to
the demo data with the account's name and let `app.js` carry on to onboarding; its first
save creates the account's rows. A wrong code shows the server's message under the boxes.
**Resend code** calls `POST /api/auth/resend` (at most once every 30 seconds).
Emails go out over SMTP (`EmailSender`); with no SMTP set up in Development the code is
printed in the server window instead.

**Continue with Google:** the bridge sends the browser to `/api/auth/google`, which
hands over to ASP.NET Core's Google handler. Google sends the person back to
`/signin-google`; `GoogleSignIn.OnCreatingTicketAsync` takes the verified email, finds or
creates the account (`UserRepository.SignInWithGoogleAsync`, which also marks it verified),
and swaps Google's claims for ours, so the cookie is the same as after a password sign-in.
The browser lands on `/?signin=google`; the bridge opens the right page (onboarding for a
new account, whose name comes from `GET /api/auth/me`).

**Signing out:** `app.js` saves `signed:false`. The bridge notices the change from
`true` to `false`, sends any unsaved changes, calls `POST /api/auth/logout`, deletes the
local copy, and reloads the home page. If that last save failed, the local copy is
**kept** (with its pending flag) and sent after the next sign-in to the same account.

**The cookie** (`legatus.auth`) is encrypted and signed by ASP.NET Core and holds two
claims: the user's **id** and **email**. It is `HttpOnly` (JavaScript cannot read it),
`SameSite=Lax`, lasts 30 days and renews itself while you use the app. With "Keep me
signed in" unticked it ends when the browser closes.

**Is the account still there?** A cookie can outlive its account — for example after the
database is rebuilt, when user ids start again at 1. So on every request that carries a
cookie, `CheckUserStillExistsAsync` (in `Program.cs`, hooked to the cookie's
`OnValidatePrincipal` event) calls `UserRepository.ExistsAsync(userId, email)`. If no row
has that id **and** that email, the cookie is rejected and removed, and the person has to
sign in again. Checking the email too means an old cookie can never open a *different*
new account that happens to get the same id.

**Rate limiting:** signup, login, verify and resend share a limit of **10
requests per minute per IP address** (fixed window). The 11th gets `429 Too Many
Requests`. This slows down password guessing. Logout is not limited.

---

## 6. How state is saved

### The shape of the data

`app.js` keeps **everything** a user has in **one JavaScript object** (we call it the
*state*): settings, agents, projects, chats, messages, memory. It saves the whole object
to `localStorage['legatus.v3']` whenever something changes. Roughly:

```js
{
  v: 3, brand: "Legatus", theme: "light", memoryMode: "smart", signed: true, onboarded: true,
  user: { name, email, plan },
  agents: { moderator: {...}, athena: {...}, ... },     // object keyed by agent id
  defaultRoster: ["moderator", "athena", "josh", "andrew"],
  aboutYou: ["fact", ...],
  projects: [ { id, name, desc, instructions, roster:[...], files:[...], memoryMode, updated } ],
  chats: [ { id, title, project, agents:[...], mode, rounds, chatty, starred, memoryMode,
             summary, summarisedUpTo, memory:[...], groups:{...}, updated,
             messages: [ { id, type, agent, text, group, replyTo, rel, stance, time,
                           votes:[...], files:[...], ... } ] } ],
  cur: "c1"
}
```

### From the browser to the server

`bridge.js` wraps the browser's `localStorage.setItem`. Every time `app.js` saves:

1. the browser stores it locally as usual (so the app stays fast and works offline);
2. the bridge sets `localStorage['legatus.v3.pending'] = '1'` ("not on the server yet");
3. after **800 ms of quiet** it sends the whole object with `PUT /api/state`
   (helper `putState`). Only one request runs at a time; if `app.js` saves again while
   it runs, another PUT follows right after;
4. on success it removes the pending flag — but only if nothing newer was saved
   meanwhile. On failure it logs a `[Legatus]` warning in the browser console, shows the
   toast "Couldn't save to the server. Your changes are kept in this browser." (once per
   page load) and retries every **5 seconds**. On `401` (session ended) it sends you to
   the sign-in page and keeps your unsaved changes for after you sign in;
5. when the window is hidden or closed, it saves immediately.

`localStorage['legatus.v3.owner']` remembers **which account** the local copy belongs
to, so one person's unsaved changes are never pushed into another person's account.
When the page loads, the server's copy wins — unless the local copy belongs to the same
account and still has the pending flag (then the local copy wins and is sent up).

### From JSON to tables: `StateRepository.SaveAsync`

The server turns the one big JSON object into rows in **normal (normalised) tables**:

```
state ─┬─ settings          → UserSettings (+ Users.FullName)
       ├─ aboutYou[]        → AboutUserFacts           (one row per fact)
       ├─ agents{}          → Agents  ─┬─ tools[]   → AgentTools
       │                               └─ memory[]  → AgentMemory
       ├─ defaultRoster[]   → UserDefaultRoster
       ├─ projects[]        → Projects ─┬─ roster[] → ProjectRoster
       │                                └─ files[]  → ProjectFiles
       └─ chats[]           → Chats ─┬─ agents[]    → ChatAgents
                                     ├─ memory[]    → ChatMemory
                                     └─ messages[]  → Messages ─┬─ votes[] → MessageVotes
                                                                └─ files[] → MessageFiles
```

Lists keep their order with a **`Position`** column (0, 1, 2, …). Agents, chats and
projects are linked by their real integer ids (`AgentId`, `ChatId`, `ProjectId`), while
the app's own text ids (`'athena'`, `'c1'`, `'p1'`) are kept in `AgentKey`, `ChatKey`,
`ProjectKey`. See [DATABASE.md → JSON to columns](DATABASE.md#how-the-apps-json-maps-to-columns)
for every field.

**The `Extra` column trick.** The helper class `JsonFields` has `Take...` methods that
**read a property and remove it** from the object. After all known columns are taken,
whatever is left (for example a verdict's `title` and `rec`, or a chat's `groups`) is
stored as JSON in that row's `Extra` column (checked with `ISJSON`). Keys starting with
`_` (temporary screen state like `_live`) are dropped. When loading, `Extra` is parsed
first and the columns are added on top, so **nothing the app saves is lost**, even fields
we didn't plan a column for.

**Write only what changed, in one transaction.** Every `Agents`, `Projects`, `Chats` and
`Messages` row has a `RowHash` column: the SHA-256 of that row's JSON (keys sorted, `_`
fields dropped) from the last save. A save compares each incoming row's hash with the
stored one:

```
BEGIN TRANSACTION
  EXEC sp_getapplock 'legatus-state-<userId>', Exclusive      -- one save per user at a time
  UPDATE UserSettings / Users.FullName
  rewrite AboutUserFacts and UserDefaultRoster                 -- a few short rows
  for Agents, Projects, Chats (matched by their Key):
      same hash      → skip   (only Position is updated if the order changed)
      changed hash   → UPDATE the row, rewrite its small lists (tools, memory, roster, files…)
      new key        → INSERT
      key not sent   → DELETE (agents: their places in councils first; projects: their chats keep going, without a project)
  for each chat's Messages (matched by Position):
      same hash → skip;  changed → DELETE + INSERT that one message;  new → INSERT
      rows past the end → DELETE
COMMIT
```

- **Why?** Sending one message used to rewrite every row the user had. Now it writes
  the chat's row and the one or two new messages. The transaction still makes it **all
  or nothing** — if anything fails, the old data stays exactly as it was.
- **Why a hash and not a column-by-column compare?** One 32-byte value per row says
  "has anything in this row (or its small lists) changed?". The keys are sorted before
  hashing, so the same content gives the same hash whether `app.js` built it or it was
  loaded from the server. If two equal rows were ever written differently, the only cost
  is one extra write — never wrong data.
- **Messages are matched by position** because a chat's messages are only added at the
  end or edited in place (an agent's reply finishing, a permission card being answered).
- **Why `sp_getapplock`?** Two tabs (or the browser and the desktop app) could save at
  the same moment. The lock, owned by the transaction, makes the second save wait until
  the first commits. The last save wins.
- **Why are agents updated in place instead of deleted?** The database trigger
  `trg_Agents_ProtectModerator` refuses to delete the Moderator.
- **Ids stay stable.** `AgentId`, `ProjectId` and `ChatId` never change; a `MessageId`
  changes only when that one message is edited. The app's own `...Key` columns are
  still the ids to use from outside.
- **What is not changed:** the browser still sends the whole state on each save (one
  request); only the database work got smaller.
- **Reset to the starting demo** saves the demo user, whose email is empty. The saver
  updates `Users.FullName` only when the saved `user` has an email, so a reset never
  renames the real account. The bridge also remembers the signed-in `account`
  (`{name, email}`) and, on the next save, puts them back into `app.js`'s state, so the
  app keeps showing the right name.

---

## 7. The desktop app

`Legatus.Desktop` is a WPF window (`MainWindow`) containing one WebView2 control:

1. On start it reads `ServerUrl` from its own `appsettings.json` (next to the `.exe`;
   default `http://localhost:5080`).
2. It creates the browser with its data folder at
   `%LOCALAPPDATA%\Legatus\WebView2` (that is where the cookie and `localStorage` live).
3. It navigates to the server. If that fails, it shows a friendly
   **"Can't reach the Legatus server"** page with a **Try again** link.
4. **Microphone:** `OnPermissionRequested` allows the mic automatically, but only for
   pages from `ServerUrl` (same scheme, host and port).
5. **Opening apps:** when you click **Allow once** or **Allow for this chat** on a
   *Desktop control* card, `bridge.js` reads the card's command (for example
   `desktop.open("notepad")`) and sends `{ type: "open-app", app: "notepad" }` with
   `window.chrome.webview.postMessage`. `OnWebMessageReceived` checks that the message
   came from the Legatus page and calls `DesktopActions.TryOpen("notepad")`, which only
   knows a fixed **allow-list**: `vscode`, `visualstudio`, `chrome`, `notepad`,
   `terminal`, `ssms`, `explorer`, `folder`. If the app isn't installed, the window posts
   back `open-app-failed` and the page shows a toast.

In a normal browser there is no `window.chrome.webview`, so "Allow" only shows the
prototype's simulated reply.

---

## 8. OOP concepts — what and where

| Concept | Where | What to say |
|---|---|---|
| **Interface** | `Ai/IAiProvider.cs` | `IAiProvider` is a contract: `Name`, `IsConfigured`, `ModelFor(tier)`, `StreamAsync(...)`. The gateway only knows this interface, never a concrete class. |
| **Abstract class** | `Ai/AiProviderBase.cs` | Implements `IAiProvider` and holds the shared algorithm: send the request, check the status, read the SSE stream line by line. It leaves two **abstract** steps: `CreateRequest(prompt, model)` and `ReadText(event)`, plus the abstract property `Name`. This is the *Template Method* pattern. |
| **Inheritance** | `ClaudeProvider`, `GeminiProvider`, `GroqProvider`, `OpenRouterProvider` | Each is `sealed class X : AiProviderBase` and calls the base constructor with its own options section (`: base(httpClientFactory, options.Value.Claude, ...)`). Also `GroqOptions : ProviderOptions` adds `TranscribeModel`. |
| **Polymorphism** | `Ai/AiGateway.cs` | `foreach (IAiProvider provider in _providers)` calls `provider.StreamAsync(...)`. The same line runs Claude's, Groq's, Gemini's or OpenRouter's code depending on the object. Each `override`s `CreateRequest` and `ReadText` differently (different URL, headers, JSON). |
| **Encapsulation** | everywhere | `AiProviderBase` keeps `_httpClientFactory` and `_options` `private`; children only see `protected` `ApiKey` and `MaxTokens`. `Database` hides the connection string. `StateRepository.Writer` is a `private sealed` nested class that hides the transaction. `PasswordHasher` hides the salt/iteration details behind `Hash` and `Verify`. |
| **Dependency injection** | `Program.cs` | Services are registered once (`AddSingleton<Database>()`, `AddSingleton<IAiProvider, ClaudeProvider>()` ×4, `AddHttpClient()`, `Configure<AiOptions>(...)`) and ASP.NET Core passes them into constructors and endpoint parameters. `AiGateway` asks for `IEnumerable<IAiProvider>` and `IOptions<AiOptions>`, receives all four providers, and sorts them by `Ai:Order`. |
| **Records** | `Auth/AuthEndpoints.cs`, `Ai/AiEndpoints.cs`, `Data/UserRepository.cs` | `SignUpRequest`, `SignInRequest`, `CompleteRequest`, `UserRecord` are `sealed record`s: small immutable data carriers with value equality, written in one line. |
| **Custom exception** | `Ai/IAiProvider.cs` | `AiProviderException : Exception` carries the HTTP `StatusCode` so the endpoint can answer 429 vs 502. |
| **Extension method** | `Auth/ClaimsPrincipalExtensions.cs` | `GetUserId(this ClaimsPrincipal user)` lets us write `http.User.GetUserId()`. |
| **Static helper classes** | `ApiError`, `JsonFields`, `DesktopActions`, `*Endpoints` | Stateless helpers grouped by job. |
| **Options pattern** | `Ai/AiOptions.cs` | The `"Ai"` JSON section is bound to typed classes (`AiOptions`, `ProviderOptions`, `GroqOptions`) and injected as `IOptions<AiOptions>`. |
| **Repository pattern** | `Data/UserRepository.cs`, `State/StateRepository.cs` | All SQL for a topic lives in one class; endpoints never write SQL. |

Adding a fourth AI provider means: one new class that inherits `AiProviderBase`, one
line in `Program.cs`, one options section. Nothing else changes — that is the payoff of
the interface + abstract class design.

---

## 9. Why `app.js` is kept, and why `bridge.js` exists

`app.js` is the prototype's code. We changed only two things in it (Nov 2026): the AI prompt rules (`LENGTH`, `agentPrompt`, `moderatorRoute`, the debate instructions, the Moderator's default text) and the reply renderer `md()` (code blocks and headings). Everything else is as the prototype had it.

- **The prototype was the design spec.** It already had the full UI and behaviour.
  Rewriting 1,000 dense lines would have cost weeks and introduced bugs.
- **Clear ownership for the viva.** Everything new and examinable (C#, SQL, OOP) is in
  our own files. `app.js` and `style.css` are marked as the original prototype.
- **Low coupling.** `app.js` only depends on three things: `localStorage['legatus.v3']`,
  `window.claude.use(...)`, and its own forms. `bridge.js` provides exactly those three,
  backed by the server. The bridge's header lists the few DOM ids it relies on
  (`aForm`, `fName`, `fEmail`, `fPw`, `aSubmit`, `pErr`, `keep`, `gBtn`, and the
  `<code>` line in `.perm` cards). This is the **Adapter** idea: make a new backend fit
  an existing interface.
- **The cost:** some prototype texts are now slightly out of date (for example, Chat
  settings says "In this prototype every reply comes from Claude"). We left them, to keep
  our edits to `app.js` small. See [FEATURES.md → Known gaps](FEATURES.md#known-gaps-and-prototype-texts).

---

## 10. The request pipeline (`Program.cs`)

Order matters in ASP.NET Core. Each request passes through:

```
UseDefaultFiles     "/" → "/index.html"
UseStaticFiles      serve wwwroot files (index.html, css/, js/) — no login needed
UseAuthentication   read the legatus.auth cookie → http.User
UseAuthorization    RequireAuthorization() endpoints get 401 if not signed in
UseRateLimiter      "auth" on signup/login/verify/resend (per IP), "ai" on /api/ai/complete and
                    /api/ai/transcribe, "recall" on /api/memory/rank (per account — that's why it
                    comes after authentication: it needs to know who is calling)
endpoints           AuthEndpoints, StateEndpoints, AiEndpoints
```

Because this is an API, the cookie handler's "redirect to login page" is replaced with a
plain `401` (`options.Events.OnRedirectToLogin`).
