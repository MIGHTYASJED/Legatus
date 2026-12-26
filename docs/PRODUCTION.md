# Development mode vs Production mode

ASP.NET Core reads the variable **`ASPNETCORE_ENVIRONMENT`** when the server starts and
prints it: `Hosting environment: Development` or `Hosting environment: Production`.

`dotnet run` and Visual Studio's F5 use `Properties/launchSettings.json`, which sets
**Development**. That is what we use day to day. Anything else (running the `.exe`,
`dotnet run --no-launch-profile`, a published build) is **Production** unless you set
the variable.

## What is different

| | Development | Production |
|---|---|---|
| User secrets (`dotnet user-secrets`) | **Loaded** | **Not loaded**: AI keys and email settings must come from environment variables (or `appsettings.json`) |
| Email code without SMTP settings | Printed in the server log | Sign-up/sign-in **fails** with "We couldn't send the email" (`502 email_failed`) |
| Crash details in the browser | Detailed error page for server errors | Plain error, details only in the server window |
| Everything else (database, cookies, rate limits, port 5080, AI fallback) | Same | Same |

**Tested on 30 Nov 2026** (`ASPNETCORE_ENVIRONMENT=Production`, port 5081):
- with no environment variables: the page loads, `/api/ai/status` = `{"chat":false,"transcribe":false,"memory":false}`, and sign-up returns `502` (no SMTP);
- with `Ai__Groq__ApiKey` and `Ai__Gemini__ApiKey` set as environment variables:
  `{"chat":true,"transcribe":true,"memory":true}`, and agents answer.

So **everything works in Production once the settings are environment variables**, and
email codes work once the `Email__...` variables are set.

## How to run in Production mode

Settings names use `__` (two underscores) instead of `:`.

### Option 1: just this PowerShell window (good for a demo)

```powershell
cd "E:\University\Semester 2\OOP\Project\Legatus\src\Legatus.Server"
$env:ASPNETCORE_ENVIRONMENT = "Production"
$env:Ai__Groq__ApiKey   = "gsk_..."
$env:Ai__Gemini__ApiKey = "AIza..."
$env:Email__UserName = "legatus.app.yourteam@gmail.com"
$env:Email__Password = "abcdefghijklmnop"
$env:Email__From     = "Legatus <legatus.app.yourteam@gmail.com>"
dotnet run --no-launch-profile
```

`--no-launch-profile` matters: without it, `launchSettings.json` switches back to
Development. Closing the window forgets these variables.

### Option 2: permanent for your Windows user

```powershell
setx Ai__Groq__ApiKey "gsk_..."
setx Ai__Gemini__ApiKey "AIza..."
setx Email__UserName "legatus.app.yourteam@gmail.com"
setx Email__Password "abcdefghijklmnop"
setx Email__From "Legatus <legatus.app.yourteam@gmail.com>"
```

Open a **new** terminal afterwards (`setx` doesn't change the current one). Remove one
later in *Windows Settings → System → About → Advanced system settings → Environment
Variables*. Don't run `setx ASPNETCORE_ENVIRONMENT Production` permanently unless you
want every ASP.NET app on the PC to be Production. Set it per window instead.

These environment variables also work in Development (they override user secrets).

### Option 3: a published build (a folder you can copy)

```powershell
cd "E:\University\Semester 2\OOP\Project\Legatus"
dotnet publish src\Legatus.Server -c Release -o publish\server
dotnet publish src\Legatus.Desktop -c Release -o publish\desktop
```

Then set the variables (option 1 or 2) and run `publish\server\Legatus.Server.exe`
(it is Production by default), and `publish\desktop\Legatus.Desktop.exe`. The target
PC needs the .NET 8 (or newer) runtime, SQL Server with the database, and the
WebView2 runtime.

## The desktop app

It has no Development/Production difference. It opens the URL in
`src/Legatus.Desktop/appsettings.json` (`"ServerUrl": "http://localhost:5080"`). If you
change the server port (`"Urls"` in the server's `appsettings.json`), change both.

## Putting it on the internet (not done, and not needed for the project)

Legatus is built to run **on your own PC** (`http://localhost:5080`). To host it for
other people you would also need:

- **HTTPS** (a domain + certificate, e.g. behind IIS, nginx or Azure App Service), and
  `Urls` changed to listen beyond `localhost`;
- a SQL Server reachable from the host, with a **SQL login** instead of Windows login
  (see [SETUP.md → SQL login](SETUP.md#optional-use-a-sql-login-instead-of-windows-login));
- Google sign-in's redirect URI updated to the real domain;
- the keys set as environment variables or a secret store on the host.

None of this is required for the evaluation. Run it locally.
