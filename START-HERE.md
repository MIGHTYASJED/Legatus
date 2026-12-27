# START HERE: the map of Legatus

This page tells you **where everything is**: which document answers which question,
the everyday commands, the current status, and a glossary. Every other document is
linked from here.

---

## 1. Everyday commands (copy-paste)

Start the server (keep this window open):

```powershell
cd "E:\University\Semester 2\OOP\Project\Legatus\src\Legatus.Server"
dotnet run
```

Wait for `Now listening on: http://localhost:5080`. Then either open
http://localhost:5080 in Chrome/Edge, **or** start the desktop app in a second window:

```powershell
cd "E:\University\Semester 2\OOP\Project\Legatus\src\Legatus.Desktop"
dotnet run
```

Stop the server: click its window and press `Ctrl+C`.

Is it alive and does it see an AI key? Open http://localhost:5080/api/ai/status:
`{"chat":true,"transcribe":true,"memory":true}` means yes (`memory` = vector recall available).

Save a key or setting (from any folder):

```powershell
dotnet user-secrets set "Ai:Groq:ApiKey" "gsk_..." --project "E:\University\Semester 2\OOP\Project\Legatus\src\Legatus.Server"
```

See which settings are saved (prints secrets, so don't share the output):

```powershell
dotnet user-secrets list --project "E:\University\Semester 2\OOP\Project\Legatus\src\Legatus.Server"
```

After changing C# code or `appsettings.json`: restart the server. After changing
`wwwroot` files (`app.js`, `bridge.js`, `style.css`): reload the page with `Ctrl+F5`, or
close and reopen the desktop app.

---

## 2. Where do I look for...?

| I want to... | Go to |
|---|---|
| Know what Legatus is, in 2 minutes | [README.md](README.md) |
| Install everything on a new PC, step by step | [docs/SETUP.md](docs/SETUP.md) |
| Create or rebuild the database | [docs/SETUP.md §2](docs/SETUP.md#2-create-the-database) |
| Get AI keys (Groq, Gemini, OpenRouter, Claude) and save them | [docs/SETUP.md §4](docs/SETUP.md#4-ai-keys-optional-but-this-is-what-makes-agents-live) |
| **Make the 6-digit codes really arrive by email** | [docs/EMAIL.md](docs/EMAIL.md) |
| **Run in Production mode / publish a build** | [docs/PRODUCTION.md](docs/PRODUCTION.md) |
| Understand **the AI**: providers, order, models, prompts, the Moderator, memory recall | [docs/AI.md](docs/AI.md) |
| Understand the **architecture**: how a request flows, how saving works, where the OOP is | [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) |
| Know **what every file does** (incl. a map of `app.js`) | [docs/FILES.md](docs/FILES.md) |
| Understand **the database**: every table, column, key, trigger, procedure, view, and useful queries | [docs/DATABASE.md](docs/DATABASE.md) |
| See **every feature** and the code + tables behind it | [docs/FEATURES.md](docs/FEATURES.md) |
| Call the server's **HTTP endpoints** (curl examples) | [docs/API.md](docs/API.md) |
| **Fix a problem** (server won't start, login, AI errors, slow replies, mic, saving) | [docs/TROUBLESHOOTING.md](docs/TROUBLESHOOTING.md) |
| Run **diagnostics** (checklist, logs, SQL queries to see what happened) | [docs/TROUBLESHOOTING.md → Diagnostics checklist](docs/TROUBLESHOOTING.md#diagnostics-checklist) and [→ Logs](docs/TROUBLESHOOTING.md#logs-and-detailed-logging) |
| Reset my data or the whole database | [docs/TROUBLESHOOTING.md → Resetting](docs/TROUBLESHOOTING.md#resetting) |
| **Prepare for the viva** (25 likely questions with answers, quick facts, limitations) | [docs/VIVA.md](docs/VIVA.md) |

### What each document contains

| Document | Contents |
|---|---|
| [README.md](README.md) | What it does, honest limitations, diagram of the parts, 10-minute quick start, repo layout |
| [docs/SETUP.md](docs/SETUP.md) | 1 tools to install · 2 database scripts (and rebuilding) · 3 connection string (Windows or SQL login) · 4 AI keys, user secrets vs environment variables, model names · 4b email codes and Google sign-in · 5 running (two terminals / Visual Studio / VS Code) · 6 first-run walkthrough |
| [docs/EMAIL.md](docs/EMAIL.md) | OTP status, Gmail App Password steps, the exact commands, testing, what expires, SMTP error messages, other mail providers |
| [docs/PRODUCTION.md](docs/PRODUCTION.md) | Development vs Production differences (tested), 3 ways to run in Production, publishing, the desktop app's server URL, what internet hosting would need |
| [docs/AI.md](docs/AI.md) | Request path, the 4 providers and their OOP, fallback rules, `Order`, models and tiers, every prompt (agent, Moderator routing, debate, verdict, memory, summary), vector recall with keyword fallback, limits, how to change things |
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | The parts · page load flow · message flow · sign-up/sign-in flow · how state is saved (incremental, RowHash, locking) · desktop app · OOP concepts table · why `bridge.js` · request pipeline |
| [docs/FILES.md](docs/FILES.md) | Every file in the repo and what is in it, `bridge.js` function list, `app.js` section map with line numbers |
| [docs/DATABASE.md](docs/DATABASE.md) | Database type and location, ER overview, conventions, all 24 possible tables column by column (23 without vector caching), admin controls, why some FKs are NO ACTION, the trigger, the 4 procedures, the 2 views, JSON-to-columns mapping, viva queries |
| [docs/FEATURES.md](docs/FEATURES.md) | Landing, accounts, onboarding, chats, modes/@mentions/commands, debates, streaming, files, projects, agents, memory, voice, search, settings, desktop control, demo mode, known gaps |
| [docs/API.md](docs/API.md) | Every endpoint: request, response, status codes, curl |
| [docs/TROUBLESHOOTING.md](docs/TROUBLESHOOTING.md) | Server won't start · desktop app · sign-up/sign-in · demo replies · AI errors · slow/short replies · Production mode · mic · saving · resetting · logs · diagnostics checklist |
| [docs/VIVA.md](docs/VIVA.md) | 30-second pitch, demo order, OOP / database / AI questions with answers, quick facts, limitations |

---

## 3. Status (30 Nov 2026)

| Area | Status |
|---|---|
| Accounts: sign-up, sign-in, sign-out, cookie | Working |
| Email codes (OTP) | Code finished and tested. Codes are **printed in the server log** until you add a Gmail App Password ([EMAIL.md](docs/EMAIL.md)) |
| Google sign-in | Code finished, **switched off** until a Google OAuth client id/secret is added ([SETUP.md §4b](docs/SETUP.md#4b-email-codes-and-google-sign-in)) |
| AI agents | Working with **Groq** (first) and **Gemini** keys saved in user secrets. Claude and OpenRouter slots are ready (just add keys) |
| Mic (speech-to-text) | Working (uses the Groq key) |
| Saving to SQL Server | Working, incremental (only changed rows are written) |
| Memory by meaning (vector recall) | Gemini embeddings + SQL Server native vectors (2025+) or JSON/cosine fallback (2016–2022); falls back to keywords automatically |
| Desktop app (WPF + WebView2) | Working |
| Production mode | Tested: works once settings are environment variables ([PRODUCTION.md](docs/PRODUCTION.md)) |
| Not built | Code on every sign-in (2FA), images sent to the AI, agents browsing the web |

**Your secrets on this PC** (user secrets, never in the project folder): `Ai:Groq:ApiKey`,
`Ai:Gemini:ApiKey`. **Not yet set:** `Email:UserName`, `Email:Password`, `Email:From`
(for real emails), `Ai:OpenRouter:ApiKey`, `Ai:Claude:ApiKey` (both optional).

**Nothing here depends on a Claude Code or Claude Pro subscription.** The app runs on .NET +
SQL Server on your PC, and the AI comes from your own Groq/Gemini keys.

### Recent changes (Nov 2026)

- Real email codes (hashed, 10 min, 5 tries), Google sign-in (off until keys exist).
- Password reset by email code and manual paid-plan requests with admin review.
- Saves write only new/changed/removed rows (`RowHash`).
- OpenRouter added as a fourth AI provider. `Ai:Order` setting picks the order (Groq before
  Gemini because `gemini-3.8-flash` was timing out; Gemini now uses `gemini-3.5-flash`).
- Agent prompts rewritten: complete answers, do the task now, honest about not browsing,
  lists/code allowed. The Moderator now gives the chosen agent a brief.
- Themed thin scrollbars; code blocks in replies.
- **Vector recall:** memory picked by meaning (script `05_vector_memory.sql`, `EmbeddingService.cs`,
  `POST /api/memory/rank`), with keyword recall as the fallback.
- Both apps target .NET 8; install the .NET 8 SDK to build. The apps also run with a newer .NET runtime.

---

## 4. If something breaks: 60-second triage

1. **Is SQL Server running?** Win+R → `services.msc` → *SQL Server (MSSQLSERVER)* → Running.
2. **Is the server running?** http://localhost:5080/api/ai/status answers?
   If not: start it (section 1) and read the red text in its window.
3. **Signed in but nothing loads?** Press `F12` → Console in the browser for errors.
4. **AI problem?** Run this in SSMS to see what happened on the last calls:
   ```sql
   SELECT TOP 10 CalledAt, Provider, ModelName, Succeeded, DurationMs, ErrorText
   FROM Legatus.dbo.AiCalls ORDER BY CalledAt DESC;
   ```
5. Look up the message in [TROUBLESHOOTING.md](docs/TROUBLESHOOTING.md) (`Ctrl+F` the text).

---

## 5. Moving to a new PC (or a teammate's PC)

1. Install .NET SDK 8+ and SQL Server + SSMS ([SETUP.md §1](docs/SETUP.md#1-install-the-tools)).
2. Copy the `Legatus` folder.
3. Run `database\01` … `10` in SSMS, in order (05 uses JSON vectors on SQL Server 2016–2022 and native vectors on SQL Server 2025+; 06 adds admin controls, 07 manual billing, 08 password-reset codes, 09 encrypted multi-provider API keys, and 10 login lockout).
4. If the SQL Server name differs, fix the connection string in
   `src\Legatus.Server\appsettings.json` ([SETUP.md §3](docs/SETUP.md#3-point-the-server-at-your-database)).
5. Set the secrets again (user secrets don't travel with the folder): AI keys, and the email
   settings if you want real emails.
6. `dotnet run` the server, then the desktop app.

Data (accounts, chats) lives in **that PC's** SQL Server. To move data too, back up the
database in SSMS and restore it on the other PC.

---

## 6. Glossary

| Term | Meaning here |
|---|---|
| **ASP.NET Core 8** | Microsoft's C# web framework. Our server (`Legatus.Server`) uses it. |
| **Minimal API** | Endpoints written as `app.MapPost("/api/...", handler)` instead of controller classes. |
| **WPF** | Windows desktop UI framework. Our desktop app (`Legatus.Desktop`) uses it. |
| **WebView2** | The Edge browser engine inside the WPF window; it shows the same web page. |
| **SQL Server / T-SQL / SSMS** | Microsoft's relational database, its SQL dialect, and the tool to manage it. |
| **Microsoft.Data.SqlClient** | The .NET library that sends SQL to SQL Server. We write SQL by hand (no ORM). |
| **Parameterised query** | SQL with `@Name` placeholders filled safely, which prevents SQL injection. |
| **Stored procedure / trigger / view** | SQL code saved in the database: callable / runs automatically on changes / a saved SELECT. |
| **Dependency injection (DI)** | ASP.NET Core creates our classes and passes in what they need (registered in `Program.cs`). |
| **Interface / abstract class** | `IAiProvider` (the contract) / `AiProviderBase` (shared code). |
| **Template Method pattern** | Base class runs the steps; subclasses fill in the parts that differ. |
| **Adapter pattern** | `bridge.js` makes our server look like what the prototype expected. |
| **Cookie authentication** | After sign-in the browser keeps an encrypted `legatus.auth` cookie; the server reads it on every request. |
| **PBKDF2** | Slow, salted hashing for passwords and email codes, so they are never stored as plain text. |
| **OTP** | One-time password: the 6-digit email code. |
| **SMTP / App Password** | The protocol for sending email / a Gmail password just for one app. |
| **User secrets** | Settings stored outside the project (`%APPDATA%\Microsoft\UserSecrets\...`), only loaded in Development. |
| **Development / Production** | `ASPNETCORE_ENVIRONMENT`; see [PRODUCTION.md](docs/PRODUCTION.md). |
| **Rate limiting** | Max 10 auth requests/min per IP and 60 AI calls/min per account. |
| **SSE (Server-Sent Events)** | How AI companies stream text: lines starting with `data:`. |
| **Provider / fallback** | An AI company (Claude, Groq, Gemini, OpenRouter) / trying the next one if one fails. |
| **Tier (default / quick)** | Which model is used: the main one for replies, the fast one for background jobs. |
| **Tokens / MaxTokens** | Pieces of words the AI reads and writes; `MaxTokens` caps the reply length. |
| **Smart / Total recall** | How much memory goes into each prompt; see [AI.md §5](docs/AI.md#5-memory-vector-recall-with-keyword-recall-as-the-fallback). |
| **Embedding / vector** | A list of numbers (768 here) that represents a text's meaning; similar meanings point in similar directions. |
| **Vector database** | Storage + search for embeddings. Legatus uses SQL Server's native vectors on 2025+ or a JSON vector cache and C# cosine ranking on 2016–2022. |
| **Cosine distance** | How far apart two vectors point: 0 = same meaning, bigger = less related. |
| **Vector recall / keyword fallback** | Picking memory by meaning; if that fails, by shared words. |
| **RowHash** | SHA-256 of a row's JSON, used to skip unchanged rows when saving. |
| **`sp_getapplock`** | A SQL Server lock per user so two saves of the same user don't interleave. |
