# Setup guide

This guide takes you from an empty Windows PC to a running Legatus, step by step.
If something fails, look up the error in [TROUBLESHOOTING.md](TROUBLESHOOTING.md).

**The big picture first.** Legatus has three parts that you start in this order:

1. **SQL Server** — the database. It runs in the background as a Windows service.
2. **Legatus.Server** — a small web server on your PC at `http://localhost:5080`.
   It serves the web page and talks to SQL Server and the AI companies.
3. **A window to look at it** — any browser (Chrome/Edge), *or* the
   **Legatus.Desktop** app, which is a window with a built-in Edge browser.

The desktop app does **not** start the server for you. The server must be running first.

---

## 1. Install the tools

| Tool | Link | What to pick |
|---|---|---|
| .NET 10 SDK | https://dotnet.microsoft.com/download | Windows x64 installer. The server and desktop projects target .NET 10. |
| SQL Server | https://www.microsoft.com/sql-server/sql-server-downloads | **Express** (small) or **Developer** (full). Both free. "Basic" install is fine |
| SSMS | https://learn.microsoft.com/sql/ssms/download-sql-server-management-studio-ssms | Latest version |
| Visual Studio 2022 *(option A)* | https://visualstudio.microsoft.com/vs/ | Community edition. Tick the workloads **ASP.NET and web development** and **.NET desktop development** |
| VS Code *(option B)* | https://code.visualstudio.com | Then install the **C# Dev Kit** extension |
| WebView2 Runtime | https://developer.microsoft.com/microsoft-edge/webview2/ | Already installed on Windows 11 and updated Windows 10. Only needed for the desktop app |

Check .NET in a new terminal (PowerShell or Command Prompt):

```powershell
dotnet --version        # must print 10.x
dotnet --list-sdks
```

> **Tip — which SQL Server name do I have?**
> - Installed **Developer** with defaults → server name is `localhost` (a "default instance").
> - Installed **Express** with defaults → server name is `localhost\SQLEXPRESS` (a "named instance").
> - Not sure? Open SSMS. The "Server name" box remembers it, or press **Win+R**, type
>   `services.msc`, and look for **SQL Server (MSSQLSERVER)** (= `localhost`) or
>   **SQL Server (SQLEXPRESS)** (= `localhost\SQLEXPRESS`).
> - Visual Studio also installs **LocalDB**: `(localdb)\MSSQLLocalDB`. It works too.

---

## 2. Create the database

1. Open **SSMS**. Server name: `localhost` (or `localhost\SQLEXPRESS`).
   Authentication: **Windows Authentication**. Tick **Trust server certificate** if shown. Click **Connect**.
2. **File → Open → File…** and open `database\01_create_database.sql`. Press **F5** (Execute).
3. Do the same for `database\02_tables.sql`, then `database\03_triggers_procedures_views.sql`,
   then `database\04_email_codes_and_faster_saves.sql`, `database\05_vector_memory.sql`,
   `database\06_admin_controls.sql`, `database\07_manual_billing.sql`, and
   `database\08_password_reset.sql`, `database\09_multi_provider_keys.sql`, then
   `database\10_login_lockout.sql`.
   **The order matters.** 02 needs the database from 01; 03 through 07 follow the tables from 02.
   05 adds JSON-backed vector memory on SQL Server 2016–2022, or native vector memory on
   SQL Server 2025+. Versions older than SQL Server 2016 use keyword recall. 06 adds the
   admin and daily-usage tables; 07 adds the manual billing review queue; 08 adds
   password-reset codes; 09 adds encrypted multi-provider API keys; 10 adds the failed-login counter.
4. Check: in Object Explorer, right-click **Databases → Refresh**. Open **Legatus → Tables**.
   You should see the 23 relational tables plus one vector-cache table on SQL Server 2016+
   (`MemoryEmbeddingsJson` on SQL Server 2016–2022 or `MemoryEmbeddings` on 2025+), including
   `dbo.Users`, `dbo.Agents`, `dbo.Chats`, `dbo.EmailCodes`, `dbo.PasswordResetCodes`, `dbo.UserDailyUsage`,
   `dbo.ProviderApiKeys`, `dbo.ProviderApiKeyEntries`, `dbo.AdminAuditLog`, …).

> **Upgrading an older database?** Run `04_email_codes_and_faster_saves.sql`,
> `05_vector_memory.sql`, `06_admin_controls.sql`, `07_manual_billing.sql`,
> `08_password_reset.sql`, `09_multi_provider_keys.sql`, and `10_login_lockout.sql`.
> It adds what is missing and keeps all data. Existing accounts count as already verified.

Prefer the command line? `sqlcmd` works too (run from the repo folder):

```powershell
sqlcmd -S localhost -E -C -I -i database\01_create_database.sql
sqlcmd -S localhost -E -C -I -i database\02_tables.sql
sqlcmd -S localhost -E -C -I -i database\03_triggers_procedures_views.sql
sqlcmd -S localhost -E -C -I -i database\04_email_codes_and_faster_saves.sql
sqlcmd -S localhost -E -C -I -i database\05_vector_memory.sql
sqlcmd -S localhost -E -C -I -i database\06_admin_controls.sql
sqlcmd -S localhost -E -C -I -i database\07_manual_billing.sql
sqlcmd -S localhost -E -C -I -i database\08_password_reset.sql
sqlcmd -S localhost -E -C -I -i database\09_multi_provider_keys.sql
sqlcmd -S localhost -E -C -I -i database\10_login_lockout.sql
```

(`-E` = Windows login, `-C` = trust the server certificate, `-I` = `QUOTED_IDENTIFIER ON`,
which the filtered index needs — the scripts also set it themselves. Use
`-S localhost\SQLEXPRESS` for Express.)

> Running `02_tables.sql` a second time fails with "There is already an object named 'Users'".
> That is expected: it creates tables and does not drop them. `01`, `03`, `04`, `05`, `06`,
> `07`, `08`, `09`, and `10` are safe to run again.

### Admin dashboard

The admin account is the email configured as `Admin:Email` in
`src\Legatus.Server\appsettings.json` (currently `legatusai.app@gmail.com`). Sign in to that
verified account, then open **Admin** in the sidebar. The server checks this allow-list on every
admin API request; hiding the link is not the security control.

The dashboard can search users, assign **Free / Pro / Ultra**, review blocked logins in
**Blocked users**, approve a user to unblock the account or keep it blocked, review manual
payment screenshots in **Payments**, suspend/reactivate accounts, review AI calls, and manage
shared provider keys. The sign-in page warns after the 12th incorrect password; the 13th
blocks the account until an admin approves access.
Approved payment requests activate the requested plan; rejected requests leave the plan unchanged.
Daily AI reply-request limits are **25 / 1,000 /
unlimited**; each `/api/ai/complete` request counts once, including a request that later fails.
Free allows 3 council agents and 2 debate rounds; Pro/Ultra allow up to 5 rounds. The existing
per-minute rate limit still applies to every plan. Manual billing details come from
`Billing:BankAccountNumber`; keep them out of checked-in `appsettings.json`. For development,
set them with `dotnet user-secrets set "Billing:BankAccountNumber" "your-account-details"`
from the server project folder. In production, set `Billing__BankAccountNumber` in the
deployment's secret/environment-variable store. A user can submit one pending payment request
at a time from **Plan & billing** in the account menu.

If an account was first created with Google, it has no password for manual sign-in yet.
After Google sign-in, Legatus immediately opens **Set a password**. Choose one there (no
current password is needed); the same account can then use either sign-in method. Accounts
that already have a password won't see this prompt.

Provider keys entered in Admin are encrypted with ASP.NET Core Data Protection before being
stored in SQL Server. Keep the Data Protection key ring with the server: on Windows it is under
the server user's local profile. If moving or hosting the server, configure a persistent,
protected key ring or the saved provider keys cannot be decrypted.

### Rebuilding the database from scratch

Do this if the schema changed (a newer `02_tables.sql`), if someone ran older scripts, or
to start empty. **It deletes all accounts and data.** Stop the server, then in SSMS on
**master**:

```sql
USE master;
IF DB_ID('Legatus') IS NOT NULL
BEGIN
    ALTER DATABASE Legatus SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE Legatus;
END
```

Then run `01`, `02`, `03`, `04`, `05`, `06` again in order and start the server. Everyone must **sign up
again**: old sign-in cookies are rejected automatically, so people just see the sign-in
page. More detail: [TROUBLESHOOTING.md → Reset the whole database](TROUBLESHOOTING.md#reset-the-whole-database).

---

## 3. Point the server at your database

Open `src\Legatus.Server\appsettings.json`. Find:

```json
"ConnectionStrings": {
  "Legatus": "Server=localhost;Database=Legatus;Trusted_Connection=True;TrustServerCertificate=True"
},
```

Pick the line that matches your SQL Server:

| Your setup | Connection string |
|---|---|
| Default instance, Windows login (the default) | `Server=localhost;Database=Legatus;Trusted_Connection=True;TrustServerCertificate=True` |
| SQL Express, Windows login | `Server=localhost\\SQLEXPRESS;Database=Legatus;Trusted_Connection=True;TrustServerCertificate=True` |
| LocalDB | `Server=(localdb)\\MSSQLLocalDB;Database=Legatus;Trusted_Connection=True;TrustServerCertificate=True` |
| SQL login (user + password) | `Server=localhost;Database=Legatus;User Id=legatus_app;Password=YourStrong!Pass1;TrustServerCertificate=True` |

**Inside JSON a backslash must be written twice** (`\\`). `localhost\SQLEXPRESS` becomes
`"localhost\\SQLEXPRESS"`.

What the parts mean:
- `Trusted_Connection=True` — log in as your Windows user. No password needed.
- `TrustServerCertificate=True` — the driver (Microsoft.Data.SqlClient 5) encrypts the
  connection by default and checks the server's certificate. A local SQL Server has a
  self-made certificate, so we tell the driver to trust it. Without this you get a
  "certificate chain … not trusted" error.

### Optional: use a SQL login instead of Windows login

Only if you need it (for example, a teammate's PC connects to one shared database).
Run this in SSMS (pick your own password):

```sql
-- 1. SSMS: right-click the server → Properties → Security →
--    "SQL Server and Windows Authentication mode" → OK, then restart the SQL Server service.
CREATE LOGIN legatus_app WITH PASSWORD = 'YourStrong!Pass1';
GO
USE Legatus;
CREATE USER legatus_app FOR LOGIN legatus_app;
ALTER ROLE db_datareader ADD MEMBER legatus_app;
ALTER ROLE db_datawriter ADD MEMBER legatus_app;
GRANT EXECUTE TO legatus_app;   -- for the three stored procedures
GO
```

The server also calls `sp_getapplock` when saving. Any database user may call it.

---

## 4. AI keys (optional, but this is what makes agents "live")

**With no keys at all, Legatus still works.** Agents then give the prototype's scripted
demo replies, and the mic button is hidden. Add keys when you want real answers.

### How the server picks a provider

Every agent reply goes to the **first provider that has a key**, in this order:
**Claude → Groq → Gemini → OpenRouter**. If that provider fails *before* any text arrives, the next
one is tried. So one key is enough. More keys = more backup.
The order is the `"Order"` setting under `"Ai"` in `appsettings.json`. Groq comes before
Gemini because it answers in about a second; put the provider you prefer first.

The **Groq** key also powers the **mic** (speech to text with Whisper).

### Get the keys

| Provider | Where | Notes |
|---|---|---|
| Claude (Anthropic) | https://console.anthropic.com → **API Keys** → Create key | Needs a small amount of paid credit. Key starts with `sk-ant-` |
| Gemini (Google) | https://aistudio.google.com → **Get API key** → Create API key | Has a free tier |
| Groq | https://console.groq.com/keys → **Create API Key** | Has a free tier. Starts with `gsk_`. Also needed for the mic |
| OpenRouter | https://openrouter.ai/settings/keys → **Create Key** | One key for hundreds of models. Starts with `sk-or-`. The default model `openrouter/free` uses free models, which have daily request limits (higher once you have bought a few dollars of credit) |

Pricing and free tiers change. Check each site. Treat keys like passwords: never put
them in a screenshot, a chat, or a git commit.

### Where to put the keys — pick ONE way

**Way 1 (recommended): user secrets.** Keys stay outside the project folder, so they can
never be committed by accident. Run these **inside `src\Legatus.Server`**:

```powershell
cd src\Legatus.Server
dotnet user-secrets set "Ai:Claude:ApiKey" "sk-ant-..."
dotnet user-secrets set "Ai:Gemini:ApiKey" "AIza..."
dotnet user-secrets set "Ai:Groq:ApiKey"   "gsk_..."
dotnet user-secrets set "Ai:OpenRouter:ApiKey" "sk-or-..."
dotnet user-secrets list          # shows what is saved
```

They are stored in `%APPDATA%\Microsoft\UserSecrets\legatus-server-7d2c1f0e\secrets.json`
(the id comes from `<UserSecretsId>` in `Legatus.Server.csproj`).
In Visual Studio you can also right-click **Legatus.Server → Manage User Secrets**.

**Important:** user secrets are only read when the server runs in the **Development**
environment. That is already arranged: `src\Legatus.Server\Properties\launchSettings.json`
sets `ASPNETCORE_ENVIRONMENT=Development`, and both `dotnet run` and **F5** in Visual
Studio use it. When the server starts you will see `Hosting environment: Development`.
If you run the server any other way (for example the `.exe` in `bin\`, `dotnet run
--no-launch-profile`, or a published build), user secrets are **not** loaded — use Way 2.

**Way 2: environment variables.** Work in every environment. A double underscore `__`
stands for the `:` in the setting name.

```powershell
# This PowerShell window only, then start the server from the same window:
$env:Ai__Claude__ApiKey = "sk-ant-..."
$env:Ai__Groq__ApiKey   = "gsk_..."
dotnet run
```

```bat
:: Command Prompt, this window only:
set Ai__Gemini__ApiKey=AIza...
dotnet run
```

To make it permanent for your Windows user: `setx Ai__Gemini__ApiKey "AIza..."`, then
**open a new terminal** (setx does not change the window you are in).

**Way 3: `appsettings.json`.** Paste the key between the quotes of `"ApiKey": ""`.
Simple, but **the key is then inside the repo** — do not commit that file with a key in it.

If the same setting is in several places, the later one wins:
`appsettings.json` → user secrets (Development only) → environment variables → command line.

### Model names

The models are set in `appsettings.json` under `"Ai"`:

```json
"Ai": {
  "MaxTokens": 2048,
  "Order": "Claude, Groq, Gemini, OpenRouter",
  "EmbeddingModel": "gemini-embedding-001",
  "Claude": { "ApiKey": "", "Model": "claude-haiku-5-5", "QuickModel": "" },
  "Gemini": { "ApiKey": "", "Model": "gemini-3.5-flash", "QuickModel": "gemini-3.5-flash-lite" },
  "Groq":   { "ApiKey": "", "Model": "openai/gpt-oss-120b", "QuickModel": "openai/gpt-oss-20b",
              "TranscribeModel": "whisper-large-v3-turbo" },
  "OpenRouter": { "ApiKey": "", "Model": "openrouter/free", "QuickModel": "" }
}
```

These were the current ids in November 2026. (Groq shut down the Llama models for free and
developer accounts in August 2026; `gpt-oss` is Groq's own replacement.) `openrouter/free` is not one model: OpenRouter
picks a free model that is available right now. To pin one, use an id from
https://openrouter.ai/models, for example a paid model or one ending in `:free`.

- `Model` is used for normal agent replies and debate verdicts (the **default** tier).
- `QuickModel` is used for small background jobs: the Moderator choosing who speaks,
  writing memory notes, and the rolling summary (the **quick** tier). If it is empty
  (`""`), `Model` is used instead.
- `TranscribeModel` is the speech-to-text model for the mic.
- `MaxTokens` caps the length of every reply. Gemini 3 and `gpt-oss` "think" before they
  answer, and that thinking counts towards this limit, so it is 2048 rather than 1024.
  (`GeminiProvider` asks for the lowest level, `thinkingLevel = "low"`.)

**AI companies retire model names regularly.** If you get a `404` or "model not found"
error, look up the current ids and update `appsettings.json` (or set them as secrets,
for example `dotnet user-secrets set "Ai:Claude:Model" "..."`):

- Claude: https://docs.claude.com/en/docs/about-claude/models/overview
- Gemini: https://ai.google.dev/gemini-api/docs/models
- Groq: https://console.groq.com/docs/models
- OpenRouter: https://openrouter.ai/models

---

## 4b. Email codes and Google sign-in

(How the AI side works in depth: [AI.md](AI.md). Running in Production mode:
[PRODUCTION.md](PRODUCTION.md).)

Both are optional while you develop. For local development, store credentials in .NET user
secrets. For a deployed app, use the hosting provider's secret settings or environment
variables. Do not put SMTP passwords or OAuth client secrets in `appsettings.json` or commit
them to Git.

### Email codes (SMTP)

The full step-by-step guide, with errors and what expires, is [EMAIL.md](EMAIL.md).

Without an SMTP account the server still works: in Development (`dotnet run`) it **prints the
code in the server window** instead of emailing it — look for `Your Legatus code is 123456`.
To really send emails with Gmail:

1. Turn on 2-Step Verification for the Gmail account, then create an **app password** at
   https://myaccount.google.com/apppasswords (16 letters).
2. Save the settings (from `src\Legatus.Server`):
   ```powershell
   dotnet user-secrets
    set "Email:UserName" "yourname@gmail.com"
   dotnet user-secrets set "Email:Password" "your16letterapppassword"
   dotnet user-secrets set "Email:From" "Legatus <yourname@gmail.com>"
   ```
   `Email:Host` is already `smtp.gmail.com` and `Email:Port` is `587`. Another provider works
   too: set its host and use a port with STARTTLS (587), not 465.

A code lasts **10 minutes** and allows **5 tries**; "Resend code" works once every 30 seconds.

### Google sign-in

1. Go to https://console.cloud.google.com → create a project → **APIs & Services →
   OAuth consent screen**: choose **External**, fill in the app name and your email, and
   add yourself (and your teammates) as **test users**.
2. **Credentials → Create credentials → OAuth client ID** → **Web application**.
   Under **Authorised redirect URIs** add exactly: `http://localhost:5080/signin-google`
3. Copy the **Client ID** and **Client secret**, then:
   ```powershell
   dotnet user-secrets set "Authentication:Google:ClientId" "....apps.googleusercontent.com"
   dotnet user-secrets set "Authentication:Google:ClientSecret" "..."
   ```
4. Restart the server. **Continue with Google** now goes to Google and back.

Google sign-in uses the account with the same email if there is one (and marks it verified);
otherwise it creates one. Accounts made this way have no password.

---

## 5. Run it

### Option A — two terminals (works everywhere)

Terminal 1 — the server:

```powershell
cd src\Legatus.Server
dotnet run
```

Wait until you see:

```
info: Microsoft.Hosting.Lifetime[14]
      Now listening on: http://localhost:5080
info: Microsoft.Hosting.Lifetime[0]
      Hosting environment: Development
```

Leave it running. Press **Ctrl+C** to stop it later.

Always `cd` into `src\Legatus.Server` first. The server looks for `appsettings.json` in
the folder you start it from; starting it from another folder can make it miss the file.

Terminal 2 — pick one:
- **Browser:** open http://localhost:5080 in Chrome or Edge.
- **Desktop app:**
  ```powershell
  cd src\Legatus.Desktop
  dotnet run
  ```

The port `5080` is set in **two** places. If you change it, change both:
- `src\Legatus.Server\appsettings.json` → `"Urls": "http://localhost:5080"`
- `src\Legatus.Desktop\appsettings.json` → `"ServerUrl": "http://localhost:5080"`

### Option B — Visual Studio 2022 (both at once)

1. Open `Legatus.sln`.
2. In **Solution Explorer**, right-click the **Solution 'Legatus'** → **Configure Startup Projects…**
3. Choose **Multiple startup projects**. Set **Action = Start** for both
   `Legatus.Server` and `Legatus.Desktop`. Use the arrows to put **Legatus.Server first**.
4. Click **OK**, then press **F5** (debug) or **Ctrl+F5** (no debugger).

A console window (the server) and the Legatus window open. If the desktop window wins
the race and shows **"Can't reach the Legatus server"**, wait two seconds and click
**Try again**.

To run only the server, right-click **Legatus.Server → Set as Startup Project**, press
**F5**, and open http://localhost:5080 yourself (the launch profile does not open a browser).

### Option C — VS Code

1. **File → Open Folder…** and pick the repo folder. Let C# Dev Kit load the solution.
2. Open two terminals (**Ctrl+Shift+`**) and run Option A's commands, one per terminal.

---

## 6. First run walkthrough

1. **Landing page.** You see the "Convene a council" page with a small animated debate.
   Try the **PKR / USD** switch under Pricing.
2. Click **Get started**. Enter your **full name**, **email**, and a **password with 8+
   characters and at least one number**. Click **Create account**.
   *(The server creates your row in `Users` and `UserSettings`, not verified yet, and emails a code.)*
3. **"Check your inbox."** Type the 6-digit code from the email (no SMTP set up? it's in the
   server window) and click **Verify email**. *(Now the server signs you in with a cookie.)*
4. **Onboarding.** Pick what brings you here, then pick your council (the Moderator is
   always included). Click **Start your first chat**.
5. **Your data is saved.** Every new account starts with a few demo chats and two demo
   projects (from the prototype) so there is something to look at. Check in SSMS:
   ```sql
   SELECT * FROM Legatus.dbo.vw_ChatOverview;
   ```
6. **Ask something.** Try `Should I learn React or Angular first?` The Moderator
   decides how to answer (this one is a decision, so likely a debate). With a key you
   get live replies; without one you get demo replies.
7. **Check the AI log** (only with keys):
   ```sql
   SELECT TOP 10 * FROM Legatus.dbo.AiCalls ORDER BY AiCallId DESC;
   ```
8. **Desktop app only:** type `open notepad`. A **Desktop control** card appears.
   Click **Allow once** — Notepad really opens.
9. **Sign out** from the menu at the bottom-left (your name → **Log out**), then sign
   in again. Your chats come back from SQL Server.

You're done. Next: [FEATURES.md](FEATURES.md) for everything you can try, or
[ARCHITECTURE.md](ARCHITECTURE.md) to understand how it works.
