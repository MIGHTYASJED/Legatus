# Every file, and what it does

Use this as a map. Paths are from the repo root. "Key members" lists the classes and
functions you are most likely to be asked about.

```
Legatus/
├─ README.md, .gitignore, Legatus.sln
├─ docs/                                   (these documents)
├─ database/
│  ├─ 01_create_database.sql
│  ├─ 02_tables.sql
│  ├─ 03_triggers_procedures_views.sql
│  ├─ 04_email_codes_and_faster_saves.sql
│  ├─ 05_vector_memory.sql
│  ├─ 06_admin_controls.sql
│  ├─ 07_manual_billing.sql
│  └─ 08_password_reset.sql
├─ tests/
│  └─ Legatus.Server.Tests/               focused tests for embedding cosine distance
└─ src/
   ├─ Legatus.Server/
   │  ├─ Legatus.Server.csproj, appsettings.json, Program.cs, ApiError.cs, AdminEndpoints.cs, BillingEndpoints.cs
   │  ├─ Properties/launchSettings.json
   │  ├─ Ai/      IAiProvider.cs, AiProviderBase.cs, ClaudeProvider.cs, GeminiProvider.cs,
   │  │           GroqProvider.cs, OpenRouterProvider.cs, AiGateway.cs, AiOptions.cs,
   │  │           AiEndpoints.cs, Transcriber.cs, EmbeddingService.cs, ProviderKeyVault.cs
   │  ├─ Auth/    AuthEndpoints.cs, AdminAccess.cs, PasswordHasher.cs, PasswordResetService.cs,
   │  │           ClaimsPrincipalExtensions.cs, EmailSender.cs, EmailVerification.cs, GoogleSignIn.cs
   │  ├─ Data/    Database.cs, UserRepository.cs, AdminRepository.cs, BillingRepository.cs, PlanUsageService.cs
   │  ├─ State/   StateEndpoints.cs, StateRepository.cs, JsonFields.cs
   │  └─ wwwroot/ index.html, css/style.css, js/bridge.js, js/app.js
   └─ Legatus.Desktop/
      ├─ Legatus.Desktop.csproj, appsettings.json
      ├─ App.xaml, App.xaml.cs
      ├─ MainWindow.xaml, MainWindow.xaml.cs
      └─ DesktopActions.cs
```

---

## Root

| File | What it does |
|---|---|
| `README.md` | Overview, quick start, links to these docs. |
| `START-HERE.md` | Master map: which document answers which question. |
| `.gitignore` | Keeps build output and personal files out of git: `bin/`, `obj/`, `.vs/`, `*.user`. |
| `Legatus.sln` | Visual Studio solution with `Legatus.Server` and `Legatus.Desktop` inside `src`, plus the `Legatus.Server.Tests` project under `tests`. Open this in Visual Studio. |
| `tests/Legatus.Server.Tests/` | .NET 10 xUnit project; covers cosine distance for identical, orthogonal, opposite and zero vectors. Run with `dotnet test Legatus.sln -c Release`. |
| `docs/*.md` | Setup, email codes, production mode, AI, architecture, files, database, features, API, troubleshooting, viva. |

---

## `database/`

Run in this order in SSMS. Details of every object: [DATABASE.md](DATABASE.md).

| File | What it does |
|---|---|
| `01_create_database.sql` | Creates the `Legatus` database if it does not exist (`IF DB_ID(N'Legatus') IS NULL`). Safe to re-run. |
| `02_tables.sql` | Creates all **17 tables** with primary keys, foreign keys (`ON DELETE CASCADE` or `NO ACTION`), `UNIQUE` and `CHECK` constraints, defaults, the **filtered unique index** `UX_Agents_OneModeratorPerUser`, and the index `IX_AiCalls_User_CalledAt`. Starts with `SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON` (needed for the filtered index). Not re-runnable (tables already exist the 2nd time). |
| `03_triggers_procedures_views.sql` | Same `SET` options, then `CREATE OR ALTER` (re-runnable): trigger `trg_Agents_ProtectModerator`, procedures `usp_CreateUser` and `usp_LogAiCall`, views `vw_ChatOverview` and `vw_AiUsageByDay`. |
| `04_email_codes_and_faster_saves.sql` | Adds `Users.EmailVerifiedAt` (existing accounts are marked verified), table `EmailCodes`, procedure `usp_SaveEmailCode`, and `RowHash BINARY(32)` on `Agents`, `Projects`, `Chats`, `Messages`. Every step checks first (`COL_LENGTH`, `OBJECT_ID`, `CREATE OR ALTER`), so it is re-runnable and upgrades an older database without losing data. |
| `05_vector_memory.sql` | Creates `MemoryEmbeddingsJson` on SQL Server 2016–2022 (raises compatibility to 130 if needed), or native `MemoryEmbeddings (Model, TextHash, Embedding VECTOR(768), CreatedAt)` on SQL Server 2025+ (sets compatibility level 170 if needed). Older versions use keyword recall. Re-runnable. |
| `06_admin_controls.sql` | Adds `Users.IsSuspended`, usage/key/audit tables, and `usp_TryConsumeDailyUsage`. Re-runnable. Run after scripts 01–05 and before starting the updated server. |
| `07_manual_billing.sql` | Adds `BillingRequests` and payment evidence storage for administrator-reviewed plan requests. Re-runnable. |
| `08_password_reset.sql` | Adds the hashed, expiring `PasswordResetCodes` table and save procedure. Re-runnable. |

---

## `src/Legatus.Server/` — the ASP.NET Core 10 server

### Project and configuration

| File | What it does |
|---|---|
| `Legatus.Server.csproj` | Web SDK project targeting `net10.0`. Nullable + implicit usings on. Packages: `Microsoft.Data.SqlClient` 5.2.2 and `Microsoft.AspNetCore.Authentication.Google` 10.0.15. Has `<UserSecretsId>legatus-server-7d2c1f0e</UserSecretsId>` so `dotnet user-secrets` works. |
| `appsettings.json` | `"Urls"` (the address: `http://localhost:5080`), `ConnectionStrings:Legatus`, `"Admin:Email"` (admin allowlist), the `"Email"` section (SMTP for verification and reset codes), `"Authentication:Google"` (OAuth client id and secret), the `"Ai"` section (keys, model names, `MaxTokens`), and log levels. Secrets and `Billing:BankAccountNumber` belong in user-secrets or environment variables, not this checked-in file. |
| `Properties/launchSettings.json` | One profile, `Legatus.Server`, used by `dotnet run` and Visual Studio F5. Sets `ASPNETCORE_ENVIRONMENT=Development` (so user secrets load) and does not open a browser. It has no `applicationUrl`, so the address still comes from `"Urls"` in `appsettings.json`. |

### Top level

| File | Key members | What it does |
|---|---|---|
| `Program.cs` | top-level statements | **Composition root.** Registers services for dependency injection (database, repositories, plan usage, provider-key vault, `PasswordHasher`, `PasswordResetService`, `EmailSender`, `EmailVerification`, cookie authentication, Google sign-in **only when its client id and secret are set**, rate-limit policies, `AiOptions`, `HttpClient`, the four `IAiProvider`s, `AiGateway`, `Transcriber`), initializes encrypted provider-key overrides, builds the middleware pipeline, and maps the endpoints. `CheckUserStillExistsAsync` validates the cookie's user id and email on every request and rejects it if the account is missing or suspended. |
| `ApiError.cs` | `ApiError.Create(status, code, message)` | Every API error has one JSON shape: `{ "code": "...", "message": "..." }`. |
| `AdminEndpoints.cs` | `AdminEndpoints.Map`; request records | Maps the admin-only dashboard, account/plan/suspension, usage, audit, and provider-key APIs. Every route verifies the signed-in email against `Admin:Email`; UI visibility is not the security boundary. |
| `BillingEndpoints.cs` | `BillingEndpoints.Map`; `ReviewBillingRequest` | Maps authenticated, rate-limited `/api/billing` routes for bank details and payment submissions; validates plan, reference, image type and size before saving evidence. |

### `Ai/` — talking to Claude, Groq, Gemini and OpenRouter

| File | Key members | What it does |
|---|---|---|
| `IAiProvider.cs` | `interface IAiProvider` (`Name`, `IsConfigured`, `ModelFor(tier)`, `StreamAsync(prompt, tier, onText, ct)`); `class AiProviderException(StatusCode, message)` | The contract every AI provider follows, and the error type they throw. |
| `AiProviderBase.cs` | `abstract class AiProviderBase : IAiProvider`; abstract `Name`, `CreateRequest(prompt, model)`, `ReadText(JsonNode)`; `StreamAsync`; `JsonBody(object)`; private `Shorten` | Shared logic: build the request, send it with `ResponseHeadersRead` (so streaming starts at once), turn non-2xx into `AiProviderException` (body shortened to 300 chars), then read the **SSE** stream line by line (`data: ...`, skipping `[DONE]`), throw on an `error` event, and pass each piece of text to `onText`. 2-minute timeout. |
| `ClaudeProvider.cs` | `sealed class ClaudeProvider : AiProviderBase` | POST `https://api.anthropic.com/v1/messages` with headers `x-api-key` and `anthropic-version: 2023-06-01`. Reads text from `content_block_delta` events (`delta.text`). |
| `GeminiProvider.cs` | `sealed class GeminiProvider : AiProviderBase` | POST `.../v1beta/models/{model}:streamGenerateContent?alt=sse` with header `x-goog-api-key`. Sets `thinkingConfig.thinkingLevel = "low"` (the lowest level every current Flash model accepts) so "thinking" uses little of the token limit. Reads `candidates[0].content.parts[].text`. |
| `GroqProvider.cs` | `sealed class GroqProvider : AiProviderBase` | POST `https://api.groq.com/openai/v1/chat/completions` (OpenAI-compatible) with `Authorization: Bearer`. Reads `choices[0].delta.content`. |
| `OpenRouterProvider.cs` | `sealed class OpenRouterProvider : AiProviderBase` | POST `https://openrouter.ai/api/v1/chat/completions` (OpenAI-compatible, same as Groq) with `Authorization: Bearer` and an `X-Title: Legatus` header. Default model `openrouter/free`. |
| `AiGateway.cs` | `sealed class AiGateway`; `IsConfigured`; `StreamAsync(userId, prompt, tier, onText, ct)`; private `LogAsync` | The **fallback chain**. Tries each configured provider in order; logs every attempt via `EXEC dbo.usp_LogAiCall`; falls back only if no text was sent yet; throws the last error if all fail, or a 503 "No AI provider is configured" if none has a key. Logging failures never break a reply. Pressing Stop is not logged as a failure. |
| `AiOptions.cs` | `AiOptions` (`MaxTokens`, `Order`, `EmbeddingModel`, `Claude`, `Gemini`, `Groq`, `OpenRouter`); `ProviderOptions` (`ApiKey`, `Model`, `QuickModel`, `IsConfigured`, `ModelFor(tier)`); `GroqOptions : ProviderOptions` (`TranscribeModel`) | Typed version of the `"Ai"` section. A provider is "configured" when it has both a key and a model. `ModelFor("quick")` returns `QuickModel` if set, else `Model`. |
| `AiEndpoints.cs` | `record CompleteRequest(Prompt, Tier)`, `record MemoryRankRequest(Query, Lists, K)`; `Map`; `CompleteAsync`; `RankMemoryAsync`; `TranscribeAsync` | `POST /api/memory/rank` (vector recall; any failure → 503 so the page uses keyword recall), `GET /api/ai/status`, `POST /api/ai/complete` (streams plain text; turns provider errors into `429 rate_limited` / `502 ai_error`), `POST /api/ai/transcribe` (`503 not_configured` without a Groq key, `502 ai_error` if Groq fails). See [API.md](API.md). |
| `EmbeddingService.cs` | `sealed class EmbeddingService`; `IsConfigured`; `RankAsync(query, lists, k, ct)`; `LogAsync`; private native/JSON ranking methods and `EmbedAsync` | **Vector recall.** Hashes each memory text (SHA-256), embeds new texts with Gemini `batchEmbedContents` (`gemini-embedding-001`, 768 dims) and caches them. SQL Server 2025+ ranks native vectors with `VECTOR_DISTANCE`; SQL Server 2016–2022 uses JSON caching and C# cosine ranking. Returns the k closest positions per list. |
| `Transcriber.cs` | `sealed class Transcriber`; `IsConfigured`; `TranscribeAsync(IFormFile, ct)` | Sends the mic recording to Groq's Whisper endpoint `.../audio/transcriptions` as multipart form data and returns the text. Accepts content types with parameters such as `audio/webm;codecs=opus` (falls back to `audio/webm`). |
| `ProviderKeyVault.cs` | `sealed class ProviderKeyVault`; `GetStatuses`; `SetAsync`; `ResolveApiKey` | Stores administrator-entered API keys encrypted with ASP.NET Core Data Protection. Key status can be queried without revealing values; the live keys override configured AI provider keys without a restart. Clearing an override falls back to configured keys. Preserve the Data Protection key ring or stored keys cannot be decrypted. |

### `Auth/` — accounts

| File | Key members | What it does |
|---|---|---|
| `AuthEndpoints.cs` | sign-up, sign-in, verification, password reset and set-password request records; `Map`; endpoint handlers; `CreatePrincipal`; `SignInCookieAsync` | Maps `/signup`, `/login`, `/verify`, `/resend`, `/password-reset/request`, `/password-reset/confirm`, `/password`, `/logout`, `/options`, `/google` and `/me`. Password reset returns the same response for known and unknown emails, requires a verified and active account, and accepts a six-digit code plus a new password. Auth routes are rate limited. |
| `EmailSender.cs` | `EmailOptions` (`Host`, `Port`, `UserName`, `Password`, `From`, `IsConfigured`); `sealed class EmailSender`; `SendAsync(to, subject, body)` | Sends a plain-text email with `SmtpClient` (STARTTLS). Not configured + Development: writes the email to the server log instead, so the app works without SMTP. |
| `EmailVerification.cs` | enums `SendCodeResult`, `CheckCodeResult`; `SendCodeAsync(userId, email)`; `CheckCodeAsync(userId, code)` | The 6-digit code: made with `RandomNumberGenerator`, emailed, stored only as a PBKDF2 hash (`usp_SaveEmailCode`). Max one email per 30 s, valid 10 minutes, 5 tries. A correct code sets `Users.EmailVerifiedAt` and deletes the code. |
| `PasswordResetService.cs` | `SendCodeAsync`; `ResetPasswordAsync`; `PasswordResetResult` | Creates and verifies one-time reset codes stored as PBKDF2 hashes in `PasswordResetCodes`; codes expire after 10 minutes, allow 5 attempts and are rate-limited to one send per 30 seconds. A successful reset updates only a verified, active account. |
| `GoogleSignIn.cs` | `OnCreatingTicketAsync`, `OnRemoteFailureAsync` | Events of ASP.NET Core's Google handler. After Google answers: requires a verified email, finds or creates the account, and replaces Google's claims with ours (same cookie as a password sign-in). On failure or cancel: back to `/?signin=google_failed#login`. |
| `PasswordHasher.cs` | `Hash(password)`, `Verify(password, stored)` | **PBKDF2** with SHA-256, 100,000 iterations, 16-byte random salt, 32-byte hash. Stored as `pbkdf2$100000$<salt base64>$<hash base64>`. Verify uses `CryptographicOperations.FixedTimeEquals` (constant time). |
| `ClaimsPrincipalExtensions.cs` | `GetUserId(this ClaimsPrincipal)` | Extension method: reads the user id from the cookie's `NameIdentifier` claim. |
| `AdminAccess.cs` | `AdminAccess.IsAdmin` | Checks the authenticated account email against the configured `Admin:Email`. |

### `Data/` — SQL access

| File | Key members | What it does |
|---|---|---|
| `Database.cs` | `OpenAsync()`; static `Command(connection, transaction, sql, params (Name, Value)[])` | The one place connections and commands are made. Reads `ConnectionStrings:Legatus` (throws a clear error if missing). `Command` adds **named parameters** (never string concatenation → no SQL injection), sends `null` as SQL `NULL`, and sends `DateTime` as `DATETIME2` so milliseconds are kept. |
| `UserRepository.cs` | `record UserRecord(UserId, FullName, PasswordHash, EmailVerified)`; `NoPassword`; `CreateAsync`; `FindByEmailAsync`; `GetNameAsync`; `SignInWithGoogleAsync`; `ExistsAsync`; `RecordLoginAsync` | `CreateAsync` runs `EXEC dbo.usp_CreateUser`; on error **2627** (duplicate email) it gives an **unverified** account with that email the new name and password, and returns `null` only if the account is verified. `SignInWithGoogleAsync` finds or creates the account, marks it verified, and removes the password of an account that was never verified. `ExistsAsync(userId, email)` is used by the cookie check. `RecordLoginAsync` sets `LastLoginAt`. |
| `BillingRepository.cs` | billing request creation, user history, pending requests, evidence retrieval and review | Stores manual payment requests and image evidence; administrator approval updates the user's plan and records an audit event. |

### `State/` — saving the app's data

| File | Key members | What it does |
|---|---|---|
| `StateEndpoints.cs` | `Map` | `GET /api/state` (200 JSON, or 204 if never saved) and `PUT /api/state` (204). Both need sign-in. |
| `StateRepository.cs` | `LoadAsync(userId)`; `SaveAsync(userId, state)`; private `SaveSettingsAsync`, `SaveAgentsAsync`, `SaveProjectsAsync`, `SaveChatsAsync`, `SaveChatRowAsync`, `SaveMessagesAsync`, `InsertMessageAsync`, `SaveAgentListAsync`, `SaveTextListAsync`, `ReadStoredMessagesAsync`, `RowHash`; reader helpers `Str/Int/Bool/Time`; nested `Writer` class (`Command`, `ExecAsync`, `InsertAsync`, `ReadStoredAsync`, `SetPositionAsync`); record `StoredRow(Id, Position, Hash)` | **JSON ⇄ tables.** Load = one batch of 15 `SELECT`s read with `NextResultAsync`, using dictionaries (`agentsById`, `chatsById`, …) to attach child rows to their parents. Save = one transaction with `sp_getapplock` that writes **only what changed**: each agent, project, chat and message is compared with its stored `RowHash` (SHA-256 of its JSON, keys sorted) and skipped if equal; changed rows are updated, new ones inserted (`INSERT ... OUTPUT INSERTED.Id`), missing ones deleted. See [ARCHITECTURE.md §6](ARCHITECTURE.md#6-how-state-is-saved). |
| `JsonFields.cs` | `Take`, `TakeString/Int/Bool/Time/Array/Object`, `AsString`, `Leftover`, `RemoveTemporary`, `FromExtra`, `Set`, `ToMilliseconds` | Helpers for moving values between JSON and columns. `Take*` reads **and removes** a property; `RemoveTemporary` drops `_temporary` keys; `Leftover` returns what remains for the `Extra` column; `FromExtra` starts an object from `Extra` when loading. Times are JavaScript milliseconds since 1970 ⇄ UTC `DateTime`. |

### `wwwroot/` — the web page

| File | What it does |
|---|---|
| `index.html` | The prototype's page skeleton: landing site (`#site`), auth (`#auth`), onboarding (`#onb`), app shell (`#app` with sidebar and `#main`), popover, modal, toast, hidden file inputs. Its one script tag loads **`js/bridge.js`** (the bridge then loads `app.js`). |
| `css/style.css` | **Original prototype**, plus rules at the end: hide the prototype's "any 6 digits will work" note now that codes are real, thin scrollbars in the theme's colours, and code-block styling for agent replies. Sections: buttons/inputs, avatars, landing, auth, onboarding, app shell, chat, composer, popovers, drawer, modal, projects/agents pages, agent editor, responsive. Light/dark theme via `body[data-lg]`. |
| `js/bridge.js` | **Our glue code** (see below). |
| `js/app.js` | **Original prototype** with improved AI prompts and reply formatter (`LENGTH`, `agentPrompt`, `moderatorRoute`, debate instructions, `md()`; see [AI.md](AI.md)). The whole UI and the "room engine" (see the section map below). |

#### `js/bridge.js` — functions

| Part | Members | What it does |
|---|---|---|
| Constants | `STATE_KEY='legatus.v3'`, `PENDING_KEY='legatus.v3.pending'`, `OWNER_KEY='legatus.v3.owner'`, `VERIFY_KEY='legatus.v3.verify'` (in `sessionStorage`: the email waiting for its code), `writeLocal` (the original `setItem`) | Storage keys. |
| Helpers | `postJson`, `putState(json)` | `putState` sends `PUT /api/state`, with `keepalive` for saves under ~60 KB (so they finish even while the tab closes). |
| 1. State | wrapped `Storage.prototype.setItem`, `onAppSaved`, `pushState`, `visibilitychange` listener, `useServerState`, `markSignedOutLocally`, `clearLocal`, `startNewAccount`, `leaveAccount`, `signOut`, `sessionExpired` | Mirrors every `app.js` save to the server (800 ms debounce, one request at a time, 5 s retry, `[Legatus]` console warnings, a one-time "Couldn't save to the server" toast), clears the pending flag only when nothing newer is waiting, detects sign-out (keeps unsaved data if the final save failed), handles 401. |
| 2. Account | capture-phase listeners for sign-in/sign-up, verification/resend, password-reset request/confirm and Google sign-in; the `account` variable `{name, email}` (after "Reset to the starting demo", `onAppSaved` puts the real name/email back into `S`); click listener on `[data-perm]`; `webview` `message` listener | Checks account actions with the server before `app.js` runs; reset codes are handled through the reset forms; in the desktop app turns "Allow" into a real `open-app` message and shows a toast on `open-app-failed`. |
| 3. AI | `sample(prompt, options)`; `window.legatusRecall(query, lists, k)` (vector recall, `null` on any failure); `VOICE_STYLES`, `voiceFor`, `tts` (`speak`, `stop`, `onState`); `dictation` (`start`, `stop`, `onFinal`, `onState`, `onPartial`); `window.claude.use(name)` | `sample` streams from `/api/ai/complete`; `tts` uses `speechSynthesis`; `dictation` records with `MediaRecorder` and posts to `/api/ai/transcribe`. `use()` returns `null` for anything unavailable so `app.js` hides it or uses demo replies. |
| Start | `start()` | Fetches `/api/state`, `/api/ai/status`, `/api/auth/options` and `/api/auth/me` in parallel, prepares `localStorage`, then appends `<script src="js/app.js">`. When loaded, it fills the account name and plan from `/me`; a signed-in account with nothing saved yet starts from demo data and opens onboarding; Google sign-in opens the right page and prompts Google-only users to set a password. |

#### `js/app.js` — section map (prototype, ~1,000 lines)

Line numbers are approximate (the file was edited for prompts and vector recall). Search for
the function name with **Ctrl+F** to jump.

| Lines | Section | What lives there |
|---|---|---|
| 1–31 | Helpers & constants | `$`, `$$`, `esc` (HTML escaping), `sleep`, `uid` (random ids), `ic` + `I` (SVG icons), `MARKS` (agent shapes), `COLORS`, `VOICES`, `NAMES` (brand names) |
| 33–103 | **State** | `KEY='legatus.v3'`, `seedAgents()` (Moderator, Athena, Josh, Andrew, Mira, Zara, Sana), `seedState()` (demo chats c1–c3, projects p1–p2), loading `S` from localStorage, `save()` (250 ms debounce; drops `blob`/`url`), `A(id)`, `MEMMODES`, `memMode(chat)`, `chatById`, `projById`, `cur()` |
| 105–145 | UI helpers | `avatar`, `stack`, `toast`, `ago`, `fmtT` (12-hour times), `md` (tiny markdown), `mentionHTML`, `setBrand`, `applyTheme`, `toggleTheme`, `openPop/closePop`, `modal/closeModal` |
| 147–168 | AI capabilities | `SAMPLE`, `TTS`, `DICT` from `window.claude.use(...)`; `demoMode`; `getSample()` (10 s wait), `askText()`, `askJSON()` (extracts `{...}` from text) |
| 170–198 | Router | `route()` reads `location.hash`: `#home/#how/#pricing/#faq`, `#login/#signup/#verify/#forgot/#reset`, `#welcome`, `#projects`, `#agents`, `#new-agent`, `#project-<id>`, `#agent-<id>`, `#edit-<id>`, `#new`, `#chat-<id>`. Signed-in users opening an auth route return to their app; `go()`, `newDraft()`. |
| 200–219 | Landing | scroll links, `PRICES` (PKR/USD), live demo animation `startDemo/stopDemo` |
| 221–272 | Auth | `renderAuth(mode)`: verify screen (6 boxes), sign-in/sign-up forms, password rules, eye toggle, "Keep me signed in", password-reset request/confirmation forms, Google button |
| 274–298 | Onboarding | `PURPOSE` → starting council, `renderOnb()` steps 1–2, Skip |
| 300–351 | Sidebar | `renderSide()` (Starred/Recents, active chat sub-menu), brand popover, `renderUser()`, user menu (Settings, theme, home, Log out), `chatMenu()` (star, rename, move, delete) |
| 353–530 | **Chat view** | `renderChatView`, `renderChatHeader`, `startRename`, `emptyHTML` (roster chips + suggestions), `msgHTML` (user/note/sys/agent/verdict/perm), `fileChip`, `renderTranscript` (debate groups), `appendMsg`, `MODES`, `setMode`, `wireComposer` (Enter, mentions, drag-drop), `updateSend`, mention popup `mentionCheck/drawMentions/applyMention`, attachments `TEXTY/readFileObj/addFiles`, `onTranscriptClick` (Reply, Copy, Remember, Listen, Another round, permission buttons, Retry/Demo), `send()`, `titleOf`, `stopRun` |
| 540–807 | **Room engine** | `setBusy`, `transcriptText`, keyword recall `toks/relevant`, `lineOf`, vector recall `recallInputs`/**`prepareRecall`**/`vecRecall`, **`memoryBlock`** (Smart vs Total recall), `filesBlock`, `TEMPER`, `LENGTH`, **`agentPrompt`**, `parseMeta` (`@@ stance=…`), **`agentTurn`** (one streamed reply or demo reply, errors → sys message), `note`, `sys`, **`moderatorRoute`** / `heuristicRoute`, **`runRoom`** (modes, @mentions, slash commands, desktop intent), **`debate`** (openings, rebuttal rounds, verdict JSON), `moderatorSays`, `runFollowup`, `permission` (desktop card), **`extractMemory`**, **`updateSummary`**, `demoLine`, voices `speakLines/listenRoom`, dictation `setupDictation/updateMic/toggleDictation` |
| 809–822 | Agent picker | `agentPicker()` (add/remove agents in a chat; Moderator locked) |
| 824–863 | Drawers | `tokEst`, `openDrawer('memory')` (modes, summary, notes, about you, agent memories), `openDrawer('settings')` (name, mode, rounds, chatty, memory, delete) |
| 865–917 | Projects | `pageTop`, `renderProjects`, `newProjectModal`, `renderProject` (composer, chats, instructions, default council, memory, knowledge files, delete), `rosterModal` |
| 919–988 | Agents | `renderAgents`, `renderAgentProfile` (delete, forget memory, new chat with agent), `TPL` (templates), `renderAgentEditor` (name rules, colour, mark, temper, creativity, length, voice preview, model, tools) |
| 990–1025 | Search & Settings | `openSearch()` (Ctrl+K palette), `openSettings()` (name, theme, memory, default council, product name, live status, reset demo) |
| 1027–1036 | Keyboard | global shortcuts (see [FEATURES.md](FEATURES.md#keyboard-shortcuts)) |
| 1038 | Boot | `setBrand(S.brand); applyTheme(); route();` |

---

## `src/Legatus.Desktop/` — the WPF desktop app

| File | Key members | What it does |
|---|---|---|
| `Legatus.Desktop.csproj` | — | `WinExe`, `net10.0-windows`, `UseWPF`. Package `Microsoft.Web.WebView2` 1.0.2792.45. Copies `appsettings.json` next to the `.exe`. |
| `appsettings.json` | `"ServerUrl"` | Where the server is. Default `http://localhost:5080`. (The copy in `bin\...` is the one actually read; it is refreshed when you build.) |
| `App.xaml` / `App.xaml.cs` | `class App : Application` | WPF application; `StartupUri="MainWindow.xaml"`. No code. |
| `MainWindow.xaml` | `WebView2 x:Name="Browser"` | 1280×820 window (min 900×600), cream background, one WebView2 filling it. |
| `MainWindow.xaml.cs` | `StartBrowserAsync`, `OnPermissionRequested`, `OnWebMessageReceived`, `OnNavigationCompleted`, `IsLegatusPage`, `ReadServerUrl` | Creates WebView2 with data in `%LOCALAPPDATA%\Legatus\WebView2`; shows a message and closes if the WebView2 runtime is missing; allows the **microphone** only for the Legatus page; handles `open-app` messages from `bridge.js`; shows "Can't reach the Legatus server" if navigation fails. Has `using System.IO;` because WPF projects leave it out of the implicit usings. |
| `DesktopActions.cs` | static `TryOpen(app)`; private `Programs` dictionary | The **allow-list**: `vscode→code.cmd` (started with a hidden console window), `visualstudio→devenv`, `chrome`, `notepad`, `terminal→wt` (Windows Terminal), `ssms`, `explorer`, `folder→explorer`. Starts the program with `UseShellExecute = true` (like Win+R). Returns `false` if unknown or not installed. |
