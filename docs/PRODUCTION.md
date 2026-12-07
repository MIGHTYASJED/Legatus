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
| User secrets (`dotnet user-secrets`) | **Loaded** | **Not loaded**: credentials must come from environment variables or the host's secret store |
| Email code without SMTP settings | Printed in the server log | Sign-up/sign-in **fails** with "We couldn't send the email" (`502 email_failed`) |
| Crash details in the browser | Detailed error page for server errors | Plain error, details only in the server window |
| Everything else (database, cookies, rate limits, port 5080, AI fallback) | Same | Same |

The admin dashboard also needs `Admin:Email` set to the allowlisted account address and
the database migration `database\06_admin_controls.sql` applied. Provider keys entered in
the dashboard are encrypted with ASP.NET Core Data Protection. Configure a durable,
access-restricted key-ring directory with `DataProtection__KeyRingPath` on a live host; use
the same persistent key ring on every app instance connected to the same database. Back it
up securely. If it is lost or differs between instances, previously stored provider keys
cannot be decrypted and existing authentication cookies may stop working.

**Tested on 30 Nov 2026** (`ASPNETCORE_ENVIRONMENT=Production`, port 5081):
- with no environment variables: the page loads, `/api/ai/status` = `{"chat":false,"transcribe":false,"memory":false}`, and sign-up returns `502` (no SMTP);
- with `Ai__Groq__ApiKey` and `Ai__Gemini__ApiKey` set as environment variables:
  `{"chat":true,"transcribe":true,"memory":true}`, and agents answer.

This confirms the app can read production environment settings locally; it does not verify
any separate live host, SMTP account, Google OAuth client, or external database.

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
$env:Authentication__Google__ClientId = "your-client-id.apps.googleusercontent.com"
$env:Authentication__Google__ClientSecret = "your-client-secret"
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
setx Authentication__Google__ClientId "your-client-id.apps.googleusercontent.com"
setx Authentication__Google__ClientSecret "your-client-secret"
```

Open a **new** terminal afterwards (`setx` doesn't change the current one). Remove one
later in *Windows Settings → System → About → Advanced system settings → Environment
Variables*. Don't run `setx ASPNETCORE_ENVIRONMENT Production` permanently unless you
want every ASP.NET app on the PC to be Production. Set it per window instead.

For a deployed site, put the same setting names in the hosting provider's persistent
environment/secret configuration instead of using `setx`. Configure Google's OAuth
**Authorised redirect URI** to the exact public callback URL, for example
`https://your-domain.example/signin-google`; the local development callback is
`http://localhost:5080/signin-google`. Keep the client secret private and never commit it.

These environment variables also work in Development (they override user secrets).

### Option 3: a published build (a folder you can copy)

```powershell
cd "E:\University\Semester 2\OOP\Project\Legatus"
dotnet publish src\Legatus.Server -c Release -o publish\server
dotnet publish src\Legatus.Desktop -c Release -o publish\desktop
```

Then set the variables (option 1 or 2) and run `publish\server\Legatus.Server.exe`
(it is Production by default), and `publish\desktop\Legatus.Desktop.exe`. The target
PC needs the .NET 10 runtime, SQL Server with the database, and the
WebView2 runtime.

## The desktop app

It has no Development/Production difference. It opens the URL in
`src/Legatus.Desktop/appsettings.json` (`"ServerUrl": "http://localhost:5080"`). If you
change the server port (`"Urls"` in the server's `appsettings.json`), change both.

## Running on another device or a live host

The checked-in defaults are for local development, not a public deployment:

- `ConnectionStrings:Legatus` points to local SQL Server with Windows authentication.
- `Urls` binds to `http://localhost:5080`, which other devices cannot reach.
- `Email:Host` is `smtp.gmail.com`, but the checked-in username, password, and sender are
  empty. Gmail requires an App Password (not the normal Gmail password).
- Google OAuth client ID and secret are empty in `appsettings.json`.
- AI provider keys set with `dotnet user-secrets` exist only on that development machine.


On the host, provide settings through its secret/environment-variable store (the `__`
separator represents `:`), and never commit credentials:

| Environment variable | Purpose |
|---|---|
| `ConnectionStrings__Legatus` | Reachable production SQL Server connection string; use a dedicated SQL login/secret rather than local Windows authentication. |
| `ASPNETCORE_URLS` | Host binding, commonly `http://0.0.0.0:5080` behind a TLS-terminating reverse proxy. Serve the public site over HTTPS. |
| `Email__Host`, `Email__Port`, `Email__UserName`, `Email__Password`, `Email__From` | SMTP server, port (Gmail uses 587), account, app password, and sender address. |
| `Authentication__Google__ClientId`, `Authentication__Google__ClientSecret` | Google OAuth web-client credentials. Register `https://your-domain/signin-google` as an authorised redirect URI. |
| `Admin__Email` | The exact email address allowed to use the admin dashboard. |
| `Billing__BankAccountNumber` | Bank-transfer account shown to users submitting a manual paid-plan request. |
| `DataProtection__KeyRingPath` | Persistent directory for Data Protection keys; all instances sharing the database must use the same key ring. |
| `Ai__Claude__ApiKey`, `Ai__Gemini__ApiKey`, `Ai__Groq__ApiKey`, `Ai__OpenRouter__ApiKey` | Optional fallback provider keys. Admin-entered keys instead live in `dbo.ProviderApiKeys`. |

Apply database scripts `04` through `08` when updating an existing database; `06` creates
the admin provider-key table, and `08` creates the password-reset code table. For keys
entered through Admin to survive a move, migrate the same database **and** the Data
Protection key ring. Protect the key-ring directory with the host's appropriate ACL or
storage encryption. Do not copy only the database and expect its encrypted keys to work on
a fresh host.

For Google sign-in behind a TLS-terminating proxy, configure that host/proxy to forward the
original HTTPS scheme and have ASP.NET Core trust only the actual proxy. The OAuth callback
must use the public HTTPS domain, not `localhost`; the provider's authorised redirect URI
must match it exactly. A desktop client on another device must also point its `ServerUrl`
to the public HTTPS server instead of `localhost`.

The app's hosting configuration is generic, but SMTP delivery, Google OAuth, API calls,
SQL connectivity, and multi-instance Data Protection must be verified after configuring
the actual host and credentials. A local build alone cannot verify those external services.
