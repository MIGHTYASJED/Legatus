# Legatus — a council of AI agents

**Don't ask one AI. Convene a council.**

Legatus is a chat app where you talk to a small team of named AI agents at once.
Athena (strategist), Josh (engineer) and Andrew (skeptic) answer in turn, argue with
each other by name, and a Moderator closes every debate with one clear verdict.

It is our 2nd-semester semester project (BS Data Science, UET Lahore). It shows
object-oriented C# on the server, a hand-written SQL Server database, and a Windows
desktop app — all around a finished HTML/CSS/JS prototype that we did **not** rewrite
(we only improved its AI prompts and reply formatting).

**New here or lost? Open [START-HERE.md](START-HERE.md)**: a map of every document
and where to look for what.

---

## What it can do

- **Real accounts.** Sign up with email and password, then type the 6-digit code we email
  you. Or use **Continue with Google**. Passwords and codes are stored as PBKDF2 hashes,
  never as plain text. You stay signed in with a secure cookie.
- **Admin dashboard.** The allow-listed administrator can find users, assign Free/Pro/Ultra,
  suspend accounts, review AI usage, and manage shared provider keys. Keys are encrypted at rest.
- **Password recovery and manual billing.** Users can reset a password by email code and
  request a paid plan with payment evidence for administrator review; no payment gateway is connected.
- **Your data in SQL Server.** Agents, chats, messages, projects, account controls, billing
  requests and memory are saved in 23 relational tables plus a vector cache when enabled,
  not in a file. Each save writes only what changed.
- **Memory by meaning (vector recall).** Before each reply, the notes closest in meaning to
  your question are found with Gemini embeddings. SQL Server 2025+ ranks them with its
  native vector type; SQL Server 2016–2022 stores vectors as JSON and ranks them in the app.
  Keyword matching remains the automatic fallback.
- **Live AI agents** through Claude, with automatic fallback to Groq, then Gemini, then
  OpenRouter if one fails. Replies stream in word by word. Every AI call is logged in the `AiCalls` table.
- **Four ways to answer:** Auto (the Moderator picks), Quick (one agent), Everyone, Debate.
  Plus `@mentions`, `/debate`, `/summarize` and `/vote`.
- **Debates with verdicts:** opening statements, rebuttal rounds ("pushes back on Athena"),
  then a verdict card showing who agreed, who had conditions, and what to do next.
- **Memory:** facts about you, notes pinned in a chat, each agent's own notes, and a
  rolling summary. Choose *Smart recall* (fewer tokens) or *Total recall* (everything).
- **Projects** with shared instructions, knowledge files, a default council and memory mode.
- **Design your own agents:** name, role, instructions, colour, mark, temperament, voice.
- **Voice:** a mic button (speech-to-text with Groq Whisper) and "Listen" (read aloud with
  the Windows/browser speech engine).
- **Windows desktop app** that shows the same page, allows the mic, and can really open a
  few apps (VS Code, Chrome, Notepad, SSMS…) when you click **Allow** on a permission card.
- **Works without API keys** too: the agents then give the prototype's built-in demo replies.

See [docs/FEATURES.md](docs/FEATURES.md) for every feature and how it works end to end.

### Honest limitations

- Password reset uses an email code, so SMTP must be configured for real reset emails.
  Accounts made with Google can also set a password from profile → Settings.
- Email codes need an SMTP account (e.g. Gmail with an app password). Without one, while
  developing, the code is printed in the server window instead of emailed.
- Google sign-in needs your own Google OAuth client id and secret
  (see [SETUP.md](docs/SETUP.md#4b-email-codes-and-google-sign-in)). Without them the button only shows a message.
- Desktop control **only opens apps** from a fixed allow-list. Nothing else.
- The browser still sends the whole state on each save; the server compares it and
  writes only new, changed or removed rows.
- Images you attach are shown but **not stored** and **not sent to the AI**.
- Agents can't browse the web or open links, and their facts can be wrong (they answer
  from what the AI model learned).
- The email code is asked once, at sign-up. A code on every sign-in (2FA) isn't built.

---

## How the pieces fit

```
 ┌────────────────────────────────────┐        ┌───────────────────────────────┐
 │  Browser  (Chrome/Edge)            │        │  Legatus.Desktop  (WPF)        │
 │    or                              │        │  ┌─────────────────────────┐   │
 │  WebView2 inside the desktop app ──┼────────┼──│ WebView2 = same page    │   │
 │                                    │        │  └─────────────────────────┘   │
 │  index.html + css/style.css        │        │  • allows the mic              │
 │  js/bridge.js  ← our glue code     │        │  • "Allow" → DesktopActions    │
 │  js/app.js     ← prototype         │        │    opens VS Code, Notepad…     │
 └───────────────┬────────────────────┘        └───────────────────────────────┘
                 │  HTTP + cookie  (http://localhost:5080)
                 ▼
 ┌──────────────────────────────────────────────────────────────────────────────┐
 │  Legatus.Server  (ASP.NET Core 8, minimal APIs)                              │
 │                                                                              │
 │  /api/auth/*  ──► AuthEndpoints ─► PasswordHasher, UserRepository            │
 │  /api/state   ──► StateEndpoints ─► StateRepository (JSON ⇄ tables)          │
 │  /api/ai/*    ──► AiEndpoints ─► AiGateway ─► IAiProvider                    │
 │                                    │           ├ ClaudeProvider  ─► Anthropic │
 │                                    │           ├ GeminiProvider  ─► Google    │
 │                                    │           ├ GroqProvider    ─► Groq      │
 │                                    │           └ OpenRouterProvider ► OpenRouter│
 │                                    └► Transcriber (mic) ─────────► Groq Whisper│
 │                     all SQL goes through  Data/Database.cs                   │
 └───────────────┬──────────────────────────────────────────────────────────────┘
                 │  Microsoft.Data.SqlClient (parameterised SQL)
                 ▼
 ┌──────────────────────────────────────────────────────────────────────────────┐
 │  SQL Server  ·  database "Legatus"                                           │
 │  23 relational tables + a vector cache when enabled · 1 trigger                │
 │  4 procedures · 2 views                                                       │
 └──────────────────────────────────────────────────────────────────────────────┘
```

More detail: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

---

## Quick start (about 10 minutes)

### Prerequisites (Windows 10 or 11)

| You need | Get it from | Notes |
|---|---|---|
| .NET 8 SDK or newer | https://dotnet.microsoft.com/download | The server and desktop projects target .NET 8. |
| SQL Server 2019/2022 **Express** or **Developer** | https://www.microsoft.com/sql-server/sql-server-downloads | Both are free |
| SQL Server Management Studio (SSMS) | https://learn.microsoft.com/sql/ssms/download-sql-server-management-studio-ssms | To run the scripts |
| Visual Studio 2022 *or* VS Code | https://visualstudio.microsoft.com/vs/ · https://code.visualstudio.com | VS workloads: "ASP.NET and web development" + ".NET desktop development". VS Code: install "C# Dev Kit" |
| Microsoft Edge WebView2 Runtime | already on Windows 10/11 | Only needed for the desktop app. If missing: https://developer.microsoft.com/microsoft-edge/webview2/ |

### Steps

1. **Get the code** and open a terminal in the repo folder.

2. **Create the database.** Open SSMS, connect to your server (`localhost` or
   `localhost\SQLEXPRESS`), then open and run (**F5**) these files **in order**:
   ```
   database\01_create_database.sql
   database\02_tables.sql
   database\03_triggers_procedures_views.sql
   database\04_email_codes_and_faster_saves.sql
   database\05_vector_memory.sql
   database\06_admin_controls.sql
   database\07_manual_billing.sql
   database\08_password_reset.sql
   database\09_multi_provider_keys.sql
   database\10_login_lockout.sql
   ```
   Already have the database from before? Run `04` through `09`; they only add what is missing.
   (`05` creates a JSON-backed cache on SQL Server 2016–2022 and a native vector table on
   SQL Server 2025+. SQL Server versions older than 2016 use keyword recall.)
   Sign in with `legatusai.app@gmail.com` to see the Admin item in the sidebar. Other accounts
   cannot use the admin API, even if they navigate to its URL.

3. **Check the connection string** in `src\Legatus.Server\appsettings.json`.
   The default works for a *default instance* with Windows login:
   ```json
   "Legatus": "Server=localhost;Database=Legatus;Trusted_Connection=True;TrustServerCertificate=True"
   ```
   For **SQL Express** change `Server=localhost` to `Server=localhost\\SQLEXPRESS`
   (two backslashes inside JSON).

4. **(Optional) add an AI key.** Without keys the app still runs with demo replies.
   ```powershell
   cd src\Legatus.Server
   dotnet user-secrets set "Ai:Gemini:ApiKey" "your-key-here"
   ```
   (Claude: `Ai:Claude:ApiKey`, Groq: `Ai:Groq:ApiKey` — Groq also turns on the mic —
   OpenRouter: `Ai:OpenRouter:ApiKey`.)
   To really email the sign-up codes and switch on Google sign-in, see
   [SETUP.md §4b](docs/SETUP.md#4b-email-codes-and-google-sign-in).

5. **Start the server** (keep this window open):
   ```powershell
   cd src\Legatus.Server
   dotnet run
   ```
   Wait for `Now listening on: http://localhost:5080`.

6. **Open the app.** Either go to **http://localhost:5080** in Chrome/Edge, or start the
   desktop app in a second terminal:
   ```powershell
   cd src\Legatus.Desktop
   dotnet run
   ```

For another PC or a production host, configure the listening address, desktop `ServerUrl`,
SQL access, HTTPS, and Data Protection keys as described in
[docs/DEPLOYMENT.md](docs/DEPLOYMENT.md). `localhost` is only correct when the client and
server are on the same PC.

7. Click **Get started**, create an account, and type the 6-digit code from your email
   (no SMTP set up yet? the server window shows it: `Your Legatus code is 123456`).
   Pick your council and ask your first question.

Something went wrong? Go to [docs/TROUBLESHOOTING.md](docs/TROUBLESHOOTING.md).

### Build and test

From the repository root, build both apps and run the automated tests:

```powershell
dotnet build Legatus.sln -c Release
dotnet test Legatus.sln -c Release
```

The SQL integration tests skip unless `LEGATUS_TEST_SQL_CONNECTION_STRING` points to
SQL Server with `Database=master` and permission to create/drop a uniquely named disposable
database. See [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md#integration-tests) for details.

---

## Where to go next

| Document | Read it when you want to… |
|---|---|
| [START-HERE.md](START-HERE.md) | find which document answers your question |
| [docs/SETUP.md](docs/SETUP.md) | install everything step by step, get API keys, run from Visual Studio |
| [docs/EMAIL.md](docs/EMAIL.md) | make the 6-digit codes really arrive by email (Gmail App Password) |
| [docs/PRODUCTION.md](docs/PRODUCTION.md) | run in Production mode instead of Development, or publish a build |
| [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md) | configure server URLs, remote PC access, HTTPS and protected Data Protection keys |
| [docs/AI.md](docs/AI.md) | understand the AI providers, models, prompts, Moderator and memory recall |
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | understand how a request flows, how saving works, and where the OOP is |
| [docs/FILES.md](docs/FILES.md) | find which file does what (including a map of `app.js`) |
| [docs/DATABASE.md](docs/DATABASE.md) | understand every table, key, trigger, procedure and view |
| [docs/FEATURES.md](docs/FEATURES.md) | see every feature and the code + tables behind it |
| [docs/API.md](docs/API.md) | call the server's HTTP endpoints yourself |
| [docs/TROUBLESHOOTING.md](docs/TROUBLESHOOTING.md) | fix a problem |
| [docs/VIVA.md](docs/VIVA.md) | prepare for the viva |

## Build

```powershell
dotnet build Legatus.sln -c Release
```


## Repository layout

```
Legatus.sln
database/                         SQL scripts (run 01 through 10 in order)
src/Legatus.Server/               ASP.NET Core 8 server + the web page (wwwroot)
src/Legatus.Desktop/              WPF desktop app (WebView2)
docs/                             these documents
```

## Team

Muhammad Asjed and teammates · BS Data Science, UET Lahore · Session 2026–2030.
