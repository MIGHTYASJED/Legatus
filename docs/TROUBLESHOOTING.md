# Troubleshooting

Find your symptom, read the cause, apply the fix. If nothing matches, run the
[diagnostics checklist](#diagnostics-checklist) at the end.

**Where to look first:**
1. **The server window** (the terminal running `dotnet run`). Errors and warnings print here.
2. **The browser console**: press **F12** → **Console**. Our messages start with **`[Legatus]`**.
   In the desktop app: right-click the page → **Inspect** (or press F12).
3. **The `AiCalls` table** for anything about AI replies.

---

## Contents

- [Server won't start](#server-wont-start)
- [Desktop app problems](#desktop-app-problems)
- [Sign-up and sign-in](#sign-up-and-sign-in)
- [Agents give demo replies](#agents-give-demo-replies-instead-of-real-ones)
- [Agent errors in a chat](#agent-errors-in-a-chat)
- [Replies are slow, short or unhelpful](#replies-are-slow-short-or-unhelpful)
- [Vector recall](#vector-recall-memory-by-meaning)
- [Production mode problems](#production-mode-problems)
- [Mic and read-aloud](#mic-and-read-aloud)
- [Data not saving / data looks wrong](#data-not-saving-or-looks-wrong)
- [Resetting](#resetting)
- [Logs and detailed logging](#logs-and-detailed-logging)
- [Diagnostics checklist](#diagnostics-checklist)

---

## Server won't start

### "Failed to bind to address http://127.0.0.1:5080: address already in use"

**Cause:** another program — often an old Legatus server you forgot — already uses port 5080.

**Fix:** find and stop it:
```bat
netstat -ano | findstr :5080
taskkill /PID <the number in the last column> /F
```
Or close the other terminal / stop the other Visual Studio run. Or pick another port and
change **both** `src\Legatus.Server\appsettings.json` (`"Urls"`) and
`src\Legatus.Desktop\appsettings.json` (`"ServerUrl"`).

### "The connection string 'Legatus' is missing from appsettings.json."

**Cause:** the server could not find `ConnectionStrings:Legatus`. Usually the server was
started from the wrong folder (it reads `appsettings.json` from the folder it starts in),
or the JSON was broken while editing.

**Fix:**
- `cd src\Legatus.Server` and then `dotnet run`.
- Check `appsettings.json` is valid JSON: commas between entries, quotes around strings,
  **backslashes doubled** (`localhost\\SQLEXPRESS`). VS Code underlines JSON mistakes in red.

This error appears on the first request that needs the database, not always at start-up.

### The server starts on port 5000, not 5080

**Cause:** same as above — `appsettings.json` wasn't found, so the defaults were used.
**Fix:** start it from `src\Legatus.Server`.

### "A network-related or instance-specific error occurred while establishing a connection to SQL Server" / "error: 26 - Error Locating Server/Instance" / "error: 40"

**Cause:** the server name in the connection string is wrong, or SQL Server isn't running.

**Fix:**
1. Press **Win+R** → `services.msc`. Find **SQL Server (MSSQLSERVER)** or **SQL Server
   (SQLEXPRESS)**. Status must be **Running** (right-click → Start).
2. Match the name: `MSSQLSERVER` → `Server=localhost`; `SQLEXPRESS` →
   `Server=localhost\\SQLEXPRESS` (double backslash in JSON).
3. Test the same name in SSMS. If SSMS can't connect, the app can't either.
4. Connecting to another PC? Enable TCP/IP in **SQL Server Configuration Manager**, start
   the **SQL Server Browser** service for named instances, and allow port 1433 in the
   firewall. (For one PC, none of this is needed.)

### "Login failed for user 'DESKTOP-XXXX\yourname'" (error 18456)

**Cause:** Windows login is used, but your Windows user has no access to that SQL Server.

**Fix:** connect in SSMS as an administrator and run:
```sql
CREATE LOGIN [DESKTOP-XXXX\yourname] FROM WINDOWS;
ALTER SERVER ROLE sysadmin ADD MEMBER [DESKTOP-XXXX\yourname];   -- simplest for a dev PC
```
Or use a SQL login (see [SETUP.md §3](SETUP.md#optional-use-a-sql-login-instead-of-windows-login)).

### "Login failed for user 'legatus_app'"

**Cause:** wrong password, the login doesn't exist, or SQL Server only allows Windows logins.
**Fix:** SSMS → right-click the server → **Properties → Security → SQL Server and Windows
Authentication mode** → OK → restart the SQL Server service. Re-check the password.

### "Cannot open database "Legatus" requested by the login" (error 4060)

**Cause:** the database doesn't exist (scripts not run, or run on a different server), or
your login has no user in it.
**Fix:** run `database\01` … `06` in order **on the same server** your connection string names.
Check in SSMS: **Databases → Legatus** exists.

### "Invalid object name 'dbo.UserSettings'" / "Could not find stored procedure 'dbo.usp_CreateUser'" / "Invalid column name 'EmailVerifiedAt'" or "'RowHash'" / "Invalid object name 'dbo.EmailCodes'"

**Cause:** `02_tables.sql`, `03_triggers_procedures_views.sql` or `04_email_codes_and_faster_saves.sql`
wasn't run (or ran in `master`). A database made before email codes needs `04`; vector memory needs `05`;
the admin dashboard requires `06_admin_controls.sql`.
**Fix:** run the missing script. Each script starts with `USE Legatus;` so it lands in the
right database. Check:
```sql
SELECT name, type_desc FROM Legatus.sys.objects
WHERE type IN ('U','P','V','TR') ORDER BY type_desc, name;   -- expect 22 tables (21 without script 05), 4 procs, 2 views, 1 trigger
```

### "Invalid object name 'dbo.ProviderApiKeyEntries'" at server startup

**Cause:** `database\09_multi_provider_keys.sql` has not been run against the database used by
the server's connection string.
**Fix:** run that script in SSMS, or from the repository folder run
`sqlcmd -S localhost -E -C -I -i database\09_multi_provider_keys.sql` (adjust the server
name to match the connection string). Then restart the server.

### "The certificate chain was issued by an authority that is not trusted"

**Cause:** `Microsoft.Data.SqlClient` 5 encrypts by default and checks the server's
certificate; a local SQL Server uses a self-signed one.
**Fix:** keep `TrustServerCertificate=True` in the connection string (it's in the default).
In SSMS, tick **Trust server certificate** on the Connect dialog.

### "CREATE INDEX failed because the following SET options have incorrect settings: 'QUOTED_IDENTIFIER'" (error 1934)

**Cause:** an old copy of the scripts was run with `sqlcmd`, which turns
`QUOTED_IDENTIFIER` off by default. The current `02` and `03` scripts switch it on
themselves. **Fix:** use the current scripts, and add `-I` to `sqlcmd` to be safe. If `02`
stopped half-way, [reset the database](#reset-the-whole-database) and run all three again.

### "There is already an object named 'Users' in the database"

**Cause:** `02_tables.sql` was run twice. It's not meant to be re-run.
**Fix:** nothing is broken — the tables exist. To start fresh, see [Reset the whole database](#reset-the-whole-database).

### Build errors: "The current .NET SDK does not support targeting .NET 8.0" / "NETSDK1045"

**Cause:** the installed .NET SDK is older than 8. **Fix:** install the .NET 8 SDK or newer, then `dotnet --list-sdks`.

### "You must install or update .NET to run this application" (Framework 'Microsoft.AspNetCore.App', version '8.0.0')

**Cause:** a compatible .NET runtime is missing. **Fix:** install the .NET 8 runtime or newer,
or build and publish the app as self-contained for the target platform.

### Build error in the desktop project on a non-Windows PC

`Legatus.Desktop` targets `net8.0-windows` (WPF). It only builds on Windows. The server
builds anywhere.

### The page at http://localhost:5080 is blank or 404

**Cause:** the server was started in a way that can't find `wwwroot` (for example by
double-clicking the `.exe` in `bin\Debug\net8.0`).
**Fix:** use `dotnet run` inside `src\Legatus.Server` (or F5 in Visual Studio).

---

## Desktop app problems

### "Can't reach the Legatus server"

**Cause:** the desktop app is only a window; the server isn't running, isn't ready yet,
or runs on another address.

**Fix:**
1. Start the server first (`cd src\Legatus.Server`, `dotnet run`) and wait for
   `Now listening on: http://localhost:5080`. Then click **Try again**.
2. Check the addresses match: the page shows which URL it tried. It comes from
   `src\Legatus.Desktop\appsettings.json` → `"ServerUrl"`. The copy actually used sits
   next to the `.exe` (`src\Legatus.Desktop\bin\Debug\net8.0-windows\appsettings.json`) and
   is refreshed when you build — after editing, run `dotnet run` (which builds) or rebuild.
3. In Visual Studio with multiple startup projects, the window can open before the server
   is ready. Just click **Try again**.

### "Legatus needs the Microsoft Edge WebView2 Runtime"

**Cause:** WebView2 isn't installed (rare on Windows 10/11; possible on old or trimmed installs).
**Fix:** install the **Evergreen** runtime from
https://developer.microsoft.com/microsoft-edge/webview2/ and start Legatus again.

### "Allow" on a desktop-control card does nothing / "Couldn't open vscode on this computer."

- **In a browser**, Allow never opens apps — only the desktop app can. That's by design.
- **"Couldn't open …"**: the program isn't installed, or Windows can't find it by name.
  Test: press **Win+R** and type the program name the app uses — `code.cmd` (VS Code),
  `devenv` (Visual Studio), `chrome`, `notepad`, `wt` (Windows Terminal), `ssms`,
  `explorer`. If Win+R can't start it, neither can Legatus. Install it or add it to PATH.
- Only these names are allowed: `vscode`, `visualstudio`, `chrome`, `notepad`,
  `terminal`, `ssms`, `explorer`, `folder` (in `DesktopActions.cs`).

### The desktop app is signed in as someone else / shows old data

The desktop app has its own browser profile at `%LOCALAPPDATA%\Legatus\WebView2`
(separate from Chrome/Edge). Log out from the menu. To wipe it completely: close the
app and delete that folder.

---

## Sign-up and sign-in

| Symptom | Cause | Fix |
|---|---|---|
| "An account with this email already exists. Sign in instead." | `409 email_taken` — the email is in `Users` (emails are compared lower-case). | Sign in, or use another email. To remove it: [delete a user](#delete-one-user-completely). |
| "Too many attempts. Wait a minute and try again." | `429` — more than 10 sign-up/sign-in/code requests in one minute from your IP. All tabs and the desktop app on one PC share the limit. | Wait one minute. |
| "Email or password is incorrect." | `401 wrong_password` — unknown email or wrong password. Accounts created with **Google** initially have no password. | Check caps lock. For a Google-created account, use **Continue with Google**, then profile menu → **Settings** → **Password sign-in** to set a password (leave Current password blank). |
| "Check your name, email and password." | `400 invalid` — rare, because the form checks first. | Name 2+ chars, valid email, password 8+ chars with a digit. |
| "Can't reach the Legatus server. Is it running?" | The bridge couldn't reach the server, or the server crashed on that request (for example the database is down). | Look at the server window for the real error. |
| The **Create account** button stays grey | The form's rules aren't met yet (the "8+ characters" and "One number" chips must both be green, name 2+ letters). | Fill them in. |
| Password reset says it was requested, but no email arrives | The response intentionally does not confirm whether that address has an account. SMTP may be missing, refused, or the message may be in spam. | Check the server log for `Could not send a password reset code`; verify the address is registered and email-verified, then check SMTP settings and Spam. Existing databases must also have `08_password_reset.sql` applied. |
| The 6-digit code never arrives | No SMTP account is set up (`Email` section empty), so in Development the server **prints** the email instead. Or it's in spam. | Look in the server window for `Your Legatus code is 123456`. To really send: [SETUP.md §4b](SETUP.md#4b-email-codes-and-google-sign-in). |
| "We couldn't send the email. Try again in a minute." | `502 email_failed` — the SMTP server refused (wrong app password, wrong host/port). The server window shows why ("Could not send the code…"). | Check `Email:UserName`, `Email:Password` (a Gmail **app password**, not your normal one), `Email:Host`, port **587**. |
| "That code didn't match." | Wrong digits. Only the **newest** code works after "Resend code". | Type the newest code. |
| "This code has expired or was tried too many times." | Older than 10 minutes, or 5 wrong tries. | Click **Resend code** (after 30 seconds). |
| "Sign up again to get a new code." | The code screen was opened in a new tab or after closing the browser, so it no longer knows your email. | Sign in (or sign up) again; a new code is sent. |
| "Couldn't save the account that is signed in here." | You signed up while another account was still signed in, and its last changes couldn't be saved. | Check the server is running and try again. |
| "Google sign-in isn't set up on this server." | `Authentication:Google:ClientId` / `ClientSecret` are empty. | Use email and password, or set them up: [SETUP.md §4b](SETUP.md#4b-email-codes-and-google-sign-in). |
| "Google sign-in didn't work." | Cancelled at Google, the redirect URI doesn't match, or Google gave no verified email. The server window shows `Google sign-in failed: …`. | In Google Cloud Console the redirect URI must be exactly `http://localhost:5080/signin-google`, and your Google account must be a **test user** while the app is in testing. |
| Google says `redirect_uri_mismatch` | Same as above. | Add `http://localhost:5080/signin-google` under **Authorised redirect URIs**. |
| Signed out every time the browser closes | "Keep me signed in" was unticked. | Tick it at sign-in. |
| Everyone is signed out after the database was reset, or after their account was deleted | On every request the server checks that the cookie's account (user id **and** email) still exists (`CheckUserStillExistsAsync` in `Program.cs`). If not, the cookie is rejected. | Sign up again (the old account is gone). |

---

## Agents give demo replies instead of real ones

**Signs:** replies are short, generic and quote your question ("I'll be the annoying
one. What evidence do we actually have on '…'?"); no rows appear in `AiCalls`.

**Cause:** the server has **no usable AI key**, so `/api/ai/status` says `chat:false`
and the page uses the prototype's demo replies.

**Check:** open http://localhost:5080/api/ai/status
- `{"chat":false,...}` → the server sees no key. Continue below.
- `{"chat":true,...}` but still demo replies → reload the page (the status is read once,
  when the page loads).

**Fix:**
1. **Restart the server** after adding a key — settings are read at start-up.
2. Using **user secrets**? They only load in **Development**. The start-up log must say
   `Hosting environment: Development`. If it says `Production`, you started it without the
   launch profile (for example `dotnet run --no-launch-profile` or the `.exe`). Use plain
   `dotnet run` in `src\Legatus.Server`, or use environment variables instead.
3. Check the secret was saved **in the right project**:
   ```powershell
   cd src\Legatus.Server
   dotnet user-secrets list
   ```
   You should see `Ai:Claude:ApiKey = sk-ant-...` (or Gemini/Groq). Note the colons.
4. Using **environment variables**? They use double underscores (`Ai__Claude__ApiKey`)
   and must be set **in the same window before** `dotnet run` (or with `setx` and a
   **new** window). Check with `echo %Ai__Claude__ApiKey%` (cmd) or
   `$env:Ai__Claude__ApiKey` (PowerShell).
5. A provider also counts as "not configured" if its `Model` is empty.

---

## Agent errors in a chat

A red line appears, for example **"Athena couldn't answer: Claude answered 401: …"**,
with a **Retry** button. The text after "answered" is the AI company's own error. The
same text is in `AiCalls.ErrorText`:

```sql
SELECT TOP 20 AiCallId, Provider, ModelName, Tier, Succeeded, DurationMs, ErrorText, CalledAt
FROM Legatus.dbo.AiCalls ORDER BY AiCallId DESC;
```

Remember the fallback: you only see an error if **every** configured provider failed.
So one bad key with one good key = it still works, but each call wastes a moment on the
bad one (you'll see a failed row then a successful row in `AiCalls`).

| Error in the message / `ErrorText` | Cause | Fix |
|---|---|---|
| `answered 401` (`invalid x-api-key`, `API key not valid`, `Invalid API Key`) | Wrong, expired or revoked key; or a key pasted into the wrong provider (a Groq key in `Ai:Claude:ApiKey`). | Create a new key on the provider's site, set it again, restart the server. |
| `answered 403` | Key is valid but not allowed: account not activated, region not supported, project disabled. | Check the provider's console. |
| `answered 400` with `credit balance is too low` (Claude) | No credits on the Anthropic account. | Add credit at console.anthropic.com, or rely on Gemini/Groq. |
| `answered 404` / `model not found` / `not_found_error` / `model_not_found` / `does not exist` | The **model name** in `appsettings.json` is retired or misspelled. | Look up current ids — Claude: https://docs.claude.com/en/docs/about-claude/models/overview · Gemini: https://ai.google.dev/gemini-api/docs/models · Groq: https://console.groq.com/docs/models — and update `Model` / `QuickModel`. Restart. |
| "Too many requests right now — wait a few seconds." (`429 rate_limited`) | You hit the provider's rate limit or free-tier quota. A debate makes many calls quickly. | Wait and **Retry**. Add a second provider's key as backup. Use fewer debate rounds. |
| Gemini `answered 400` mentioning **thinking** / `thinkingLevel` | `GeminiProvider` asks for `thinkingLevel = "low"`. A model that doesn't support thinking levels (for example an old Gemini 2.x) rejects it. | Use a current Gemini 3 Flash / Flash-Lite model (e.g. the defaults). |
| Gemini or Groq replies are cut short or empty | The model's thinking plus the reply hit `Ai:MaxTokens` (2048). | Raise `MaxTokens` in `appsettings.json`. |
| `stream error: …` | The provider failed mid-stream (overloaded, safety block). | Retry. |
| `The operation was canceled` / `timeout` after ~2 minutes | Network or provider very slow. | Check your internet; retry. |
| `No AI provider is configured. Add an API key in appsettings.json.` | No keys, but the page thought there were (stale page). | Reload the page. |
| A reply stops in the middle with no error | The provider failed after sending part of the reply; the gateway can't switch provider mid-sentence. | Retry. The failure is in `AiCalls`. |
| "Your session ended. Sign in again" | The cookie expired or you signed out in another tab. | Sign in again. |

The server window also prints a warning for every failed attempt, e.g.
`warn: Legatus.Server.Ai.AiGateway[0] Claude failed: Claude answered 401: …`.

---

## Replies are slow, short or unhelpful

| Symptom | Cause | Fix |
|---|---|---|
| Every reply takes about **2 minutes** | The first provider in `Ai:Order` hangs or is overloaded (`503`), so the gateway waits for the 2-minute timeout before trying the next one. On 29 Nov 2026 this was `gemini-3.8-flash`. `AiCalls` shows a failed row with `DurationMs` ≈ 120000 before each successful one. | Put a fast provider first in `"Order"` (Groq), or change that provider's `Model` to one that works. Restart the server. |
| `answered 503` / `UNAVAILABLE` / `overloaded` | The AI company is overloaded right now. | Retry later; the fallback usually covers it. |
| Replies are only 1–2 sentences, or describe a task instead of doing it | Old prompt rules (before 29 Nov 2026) or an agent set to **Length: brief** with very short instructions. | The current `agentPrompt` rules fix this. Check **Agents → Edit → Length** and the agent's Instructions. See [AI.md §4](AI.md#4-the-prompts-all-in-appjs). |
| A reply claims it "analysed your link" or "pulled Spotify data" | The model made it up; agents can't browse. | The current prompt forbids it. If it still happens, tell the agent to work from what you typed. |
| The reply is cut off at the end | Thinking + reply hit `Ai:MaxTokens`. | Raise `MaxTokens` (e.g. 4096). |
| Changes to `app.js` / `style.css` don't show | The page or the desktop app still has the old file. | Browser: `Ctrl+F5`. Desktop app: close and reopen it. |

---

## Vector recall (memory by meaning)

Vector recall **never breaks a chat**: if it fails, keyword recall is used. To see whether it works:

| Check | Expect |
|---|---|
| http://localhost:5080/api/ai/status | `"memory":true` (needs the Gemini key and `Ai:EmbeddingModel`) |
| SQL Server 2016–2022: `SELECT COUNT(*) FROM Legatus.dbo.MemoryEmbeddingsJson;` | grows as agents get notes |
| SQL Server 2025+: `SELECT COUNT(*) FROM Legatus.dbo.MemoryEmbeddings;` | grows as agents get notes |
| `SELECT TOP 5 * FROM Legatus.dbo.AiCalls WHERE Tier = 'embed' ORDER BY CalledAt DESC;` | `Succeeded = 1` |

| Symptom | Cause | Fix |
|---|---|---|
| Server log: `Vector recall failed, the page will use keyword recall: Invalid object name 'dbo.MemoryEmbeddingsJson'` (SQL Server 2016–2022) | Script 05 not run | Run `database\05_vector_memory.sql` in SSMS |
| Script 05 prints `SQL Server 2016 or newer is needed` | Server is too old for JSON vector caching | Upgrade SQL Server or use keyword recall |
| `Embeddings answered 404` | `Ai:EmbeddingModel` name is wrong/retired | Check the models list (see [AI.md §3](AI.md#3-models-and-tiers)) |
| `Embeddings answered 429` | Gemini free-tier limit | Wait; keyword recall covers it |
| `Embeddings answered 400/403` | Gemini key missing/invalid | Fix `Ai:Gemini:ApiKey` |

---

## Production mode problems

See [PRODUCTION.md](PRODUCTION.md) for the full guide.

| Symptom | Cause | Fix |
|---|---|---|
| Log says `Hosting environment: Production` and agents give demo replies | User secrets are **not loaded** in Production. | Set the keys as environment variables (`Ai__Groq__ApiKey`…), or run plain `dotnet run` (Development). |
| "We couldn't send the email" on every sign-up, server says `Email is not set up` | Production never prints codes; it needs SMTP. | Set `Email__UserName`, `Email__Password`, `Email__From` as environment variables. See [EMAIL.md](EMAIL.md). |
| You set `$env:ASPNETCORE_ENVIRONMENT="Production"` but it still says Development | `dotnet run` uses `launchSettings.json`, which sets Development. | Use `dotnet run --no-launch-profile`. |

---

## Mic and read-aloud

### The mic button is missing

The mic shows **only if all** are true:
1. The server has a **Groq key** and a `TranscribeModel` → check
   http://localhost:5080/api/ai/status shows `"transcribe": true`. Reload the page after
   fixing.
2. The page is on **`http://localhost`** or **`https://…`**. Browsers block the mic on
   plain `http://` addresses other than localhost (for example `http://192.168.1.5:5080`
   from another PC).
3. The browser supports `MediaRecorder` (Chrome, Edge and the desktop app do).

### The mic button disappears after clicking it

You (or Windows) denied microphone permission, so the app hides it.
- **Browser:** click the lock/site icon in the address bar → Microphone → Allow → reload.
- **Windows:** Settings → Privacy & security → **Microphone** → allow access for desktop
  apps / the browser.
- **Desktop app:** the mic is allowed automatically for the Legatus page; check the
  Windows setting above.

### "Couldn't turn that into text" / "Transcription failed: …"

Groq returned an error (`502 ai_error`): wrong key, rate limit, or a retired
`TranscribeModel` (check https://console.groq.com/docs/models). Very long recordings may
exceed Groq's file size limit — keep dictation short.
"Couldn't reach the server to turn that into text" means the request itself failed —
is the server running?

### Nothing happens when I speak / no text appears

Recording only stops when you **click the mic again**; the text arrives after that (there
are no live partial results).

### Read-aloud (Listen) is silent

- Read-aloud uses **Windows' own voices** through the browser — no server, no key.
- Check the volume and output device.
- Install voices: Windows **Settings → Time & language → Speech → Manage voices → Add
  voices** (pick English ones; the app chooses among English voices).
- The very first click after loading can be silent while the voice list loads. Click again.
- No speaker buttons at all? The browser has no `speechSynthesis` (very rare).

---

## Data not saving or looks wrong

### How saving works (30-second version)

`app.js` saves to `localStorage['legatus.v3']`. `bridge.js` marks
`localStorage['legatus.v3.pending'] = '1'`, waits 800 ms of quiet, then sends the whole
thing to `PUT /api/state`. On success the pending flag is removed. On failure it retries
every 5 seconds and prints a `[Legatus]` warning in the console.

### Step 1 — is the server saving at all?

```sql
SELECT u.Email,
       FORMAT(s.StateSavedAt AT TIME ZONE 'UTC' AT TIME ZONE 'Pakistan Standard Time', 'dd MMM yyyy hh:mm:ss tt') AS LastSavedPKT
FROM Legatus.dbo.UserSettings s JOIN Legatus.dbo.Users u ON u.UserId = s.UserId;
```

Make a change in the app (e.g. star a chat), wait 2 seconds, run it again. The time
should move. If it's **NULL**, this account has never saved.

The page also tells you: if a save fails, a toast says **"Couldn't save to the server.
Your changes are kept in this browser."** (once per page load). Nothing is lost — the
bridge keeps retrying every 5 seconds and the local copy stays marked as pending.

### Step 2 — look at the browser console (F12 → Console)

| Message | Meaning | Fix |
|---|---|---|
| `[Legatus] The server could not save (HTTP 500). Retrying soon.` | The database rejected the save. The server window shows the SQL error. | See the table below. |
| `[Legatus] The server could not save (HTTP 400)...` | The saved data isn't a valid JSON object. | Clear the local copy (below). |
| `[Legatus] Could not reach the server to save. Retrying soon.` | Server not running / network. | Start the server; it will catch up automatically. |
| `[Legatus] Can't reach the server. Showing the sign-in page.` | At page load the server was down. | Start the server and reload. |
| `[Legatus] Sign-out could not reach the server.` | Logged out while the server was down. Your unsaved changes stay in this browser. | Start the server and sign in again with the same account; they are uploaded then. |

Common SQL errors behind a 500:

| SQL error | Meaning |
|---|---|
| **50001** "The Moderator cannot be deleted…" | The saved data has no Moderator (usually someone edited `localStorage` by hand). The trigger rolled back the whole save; the server still has the last good copy. **Fix:** clear the local copy (below) and reload — the server's copy comes back. |
| **2601** "…UX_Agents_OneModeratorPerUser" | The data has two Moderators. Same fix. |
| **547** "…CHECK constraint CK_…" | A value isn't allowed (e.g. theme not light/dark, memory mode not smart/total, unknown message type, `Extra` not JSON). Same fix. |
| **2628** "String or binary data would be truncated" | A value is longer than its column (e.g. an agent `Color` over 20 characters, a key over 400). Shouldn't happen from the normal UI. |

### Step 3 — inspect the local copy

In the console (F12) on the Legatus page:

```js
localStorage.getItem('legatus.v3.owner')       // which account this browser's copy belongs to
localStorage.getItem('legatus.v3.pending')     // '1' = changes not yet on the server; null = all saved
JSON.parse(localStorage.getItem('legatus.v3')) // the whole state, as app.js sees it
JSON.parse(localStorage.getItem('legatus.v3')).chats.length
```

Or **F12 → Application → Local Storage → http://localhost:5080** to see the three keys.

**Clear the local copy** (safe: the server keeps its copy):

```js
['legatus.v3', 'legatus.v3.pending', 'legatus.v3.owner'].forEach(k => localStorage.removeItem(k)); location.reload();
```

You may need to sign in again. Unsaved changes in this browser are lost.

### "My changes from the other tab/PC disappeared"

Each save sends the **whole** state and **replaces** what's on the server. Two tabs (or
the browser and the desktop app) editing at the same time: the last save wins. The
`sp_getapplock` lock stops them from corrupting each other, but it can't merge them.
Use one window at a time, and reload the other before editing.

### Images are gone after reload

By design: images are not stored (only the name).

### Every reply says "via Claude" even when Gemini answered

The tooltip text comes from the unchanged prototype. `AiCalls.Provider` shows who really answered.

---

## Resetting

### Reset your data from the app (easiest)

Your name (bottom-left) → **Settings** → **Reset to the starting demo**. Replaces all your
agents, chats and projects with the sample data and saves it. You stay signed in.

### Delete one user completely

```sql
USE Legatus;
DECLARE @UserId INT = (SELECT UserId FROM dbo.Users WHERE Email = N'test@example.com');

BEGIN TRANSACTION;
    -- Rows that point at Agents with NO ACTION go first
    DELETE FROM dbo.Chats             WHERE UserId = @UserId;
    DELETE FROM dbo.Projects          WHERE UserId = @UserId;
    DELETE FROM dbo.UserDefaultRoster WHERE UserId = @UserId;
    -- Everything else (settings, agents incl. the Moderator, facts, AI log) cascades from Users.
    -- The trigger allows the Moderator to go because its Users row is gone too.
    DELETE FROM dbo.Users             WHERE UserId = @UserId;
COMMIT;
```

Their old cookie stops working on the next request (the server checks the account still
exists), so they are sent to sign-in. Their browser may still hold a local copy; it is
replaced when someone signs in there, or clear it as shown above.

### Wipe one user's data but keep the account

```sql
USE Legatus;
DECLARE @UserId INT = (SELECT UserId FROM dbo.Users WHERE Email = N'test@example.com');

BEGIN TRANSACTION;
    DELETE FROM dbo.Chats             WHERE UserId = @UserId;
    DELETE FROM dbo.Projects          WHERE UserId = @UserId;
    DELETE FROM dbo.UserDefaultRoster WHERE UserId = @UserId;
    DELETE FROM dbo.AboutUserFacts    WHERE UserId = @UserId;
    DELETE FROM dbo.Agents            WHERE UserId = @UserId AND IsModerator = 0;   -- the Moderator stays (trigger)
    DELETE t FROM dbo.AgentTools  t JOIN dbo.Agents a ON a.AgentId = t.AgentId WHERE a.UserId = @UserId;
    DELETE m FROM dbo.AgentMemory m JOIN dbo.Agents a ON a.AgentId = m.AgentId WHERE a.UserId = @UserId;
    UPDATE dbo.UserSettings SET StateSavedAt = NULL, Onboarded = 0, CurrentChatKey = NULL, Extra = NULL
    WHERE UserId = @UserId;   -- "never saved": next sign-in starts fresh
COMMIT;
```

Then, in that user's browser, **log out** (this clears the local copy) and sign in again.
If they don't, the local copy in their browser may be uploaded again.

### Reset the whole database

Needed when the schema changed (a newer `02_tables.sql`), when someone ran older scripts,
or when you simply want an empty database. **This deletes all accounts and data.**

1. Stop the Legatus server (Ctrl+C in its window).
2. In SSMS, open a new query on **master** and run:
   ```sql
   USE master;
   IF DB_ID('Legatus') IS NOT NULL
   BEGIN
       ALTER DATABASE Legatus SET SINGLE_USER WITH ROLLBACK IMMEDIATE;   -- disconnects everyone
       DROP DATABASE Legatus;
   END
   ```
3. Run `database\01_create_database.sql`, `02_tables.sql`, `03_triggers_procedures_views.sql`,
   `04_email_codes_and_faster_saves.sql`, `05_vector_memory.sql`, `06_admin_controls.sql` again, in order.
4. Start the server again.

Afterwards **everyone must sign up again**: old sign-in cookies are rejected (the server
checks that the cookie's user id and email exist), so people land on the sign-in page.
To also remove old local copies: in each browser F12 → Application → **Clear site
data**; for the desktop app close it and delete `%LOCALAPPDATA%\Legatus\WebView2`.

---

## Logs and detailed logging

**Where:** the server writes logs to its console window (the `dotnet run` terminal, or
the console window Visual Studio opens). Nothing is written to a file.

What you normally see (`"Default": "Information"`, `"Microsoft.AspNetCore": "Warning"`):
- start-up lines: `Now listening on…`, `Hosting environment: Development`, `Content root path: …`;
- every outgoing AI request, from `System.Net.Http.HttpClient` (e.g.
  `Sending HTTP request POST https://api.anthropic.com/v1/messages` and the status code);
- `warn: Legatus.Server.Ai.AiGateway … Claude failed: …` for every failed provider;
- `warn: … Could not log the AI call: …` if writing to `AiCalls` failed (the reply still works);
- `fail: Microsoft.AspNetCore…` with the full exception for any 500 error.

**More detail for one run** (no file edits) — command-line settings win over appsettings:

```powershell
cd src\Legatus.Server
dotnet run -- --Logging:LogLevel:Default=Debug --Logging:LogLevel:Microsoft.AspNetCore=Information
```

`Microsoft.AspNetCore=Information` shows every incoming request (`Request starting HTTP/1.1
PUT http://localhost:5080/api/state …`, status, time) and authentication decisions.
`Debug` adds much more. To make it permanent, change the `"Logging"` section in
`appsettings.json`.

**Save the log to a file:**

```powershell
dotnet run *> server-log.txt
```

**In the browser:** F12 → **Network** shows every `/api/...` request with status and
timing; click one to see the request and response. Filter by `api`.

**In Development**, a 500 error also returns a detailed error page; open the failing
request in the Network tab → **Response** to read it.

---

## Diagnostics checklist

Go top to bottom; stop at the first "no".

1. **SQL Server running?** `services.msc` → SQL Server (…) = Running.
2. **Database complete?**
   ```sql
   SELECT type_desc, COUNT(*) AS N FROM Legatus.sys.objects
   WHERE type IN ('U','P','V','TR') GROUP BY type_desc;
   -- USER_TABLE 17, SQL_STORED_PROCEDURE 2, VIEW 2, SQL_TRIGGER 1
   ```
3. **Server running and in Development?** Its window shows `Now listening on:
   http://localhost:5080` and `Hosting environment: Development`.
4. **Page loads?** http://localhost:5080 shows the landing page.
5. **AI configured?** http://localhost:5080/api/ai/status → `chat` / `transcribe` true as expected.
6. **Can you sign in?** If not, read the server window while you try.
7. **Is your data saving?**
   ```sql
   SELECT u.UserId, u.Email, s.StateSavedAt, s.Onboarded, s.CurrentChatKey
   FROM Legatus.dbo.Users u JOIN Legatus.dbo.UserSettings s ON s.UserId = u.UserId;
   ```
   Make a change; `StateSavedAt` should update within ~2 seconds.
8. **Are chats and messages there?**
   ```sql
   SELECT * FROM Legatus.dbo.vw_ChatOverview ORDER BY UpdatedAt DESC;
   ```
9. **Are AI calls working?**
   ```sql
   SELECT * FROM Legatus.dbo.vw_AiUsageByDay ORDER BY CallDate DESC;     -- Calls vs Succeeded
   SELECT TOP 10 Provider, ModelName, Tier, DurationMs, ErrorText, CalledAt
   FROM Legatus.dbo.AiCalls WHERE Succeeded = 0 ORDER BY AiCallId DESC; -- why they failed
   ```
10. **Browser console clean?** F12 → Console: no `[Legatus]` warnings;
    `localStorage.getItem('legatus.v3.pending')` is `null` a few seconds after a change.
11. **Desktop only:** `src\Legatus.Desktop\bin\...\appsettings.json` has the same
    `ServerUrl` as the server's `Urls`.

Still stuck? Copy the **exact** error text from the server window and the browser
console, plus the output of steps 2, 5 and 9, and send it to the team.
