# Email codes (OTP): status and setup

## Where we are

**The code side is finished and tested.** Nothing is missing in the program. It only
needs a mail account to send from.

| Part | Status |
|---|---|
| 6-digit code made with a secure random generator (`RandomNumberGenerator`) | Done |
| Code stored only as a PBKDF2 hash in `EmailCodes` (never as plain text) | Done |
| Expires after **10 minutes**, max **5 wrong tries**, "Resend" once per **30 s** | Done |
| Password reset uses a separate hashed code, with the same expiry, attempt, and resend limits | Done |
| Account can't be used until verified (`Users.EmailVerifiedAt`) | Done |
| Sign-in to an unverified account sends a new code and opens the code screen | Done |
| Sending through SMTP (Gmail or any provider) | Done in code, **needs your Gmail settings** |
| Development without SMTP: code printed in the server log | Done |
| Production without SMTP: sign-up refuses with "We couldn't send the email" | Done (by design) |

A verification code is asked for at sign-up (or at the first sign-in of an account that
was never verified). A separate reset code is sent only after someone requests a password
reset. Normal sign-ins after verification only need email + password. A code on every
sign-in (two-factor) is **not** built.

The code lives in:
`Auth/EmailSender.cs` (sends), `Auth/EmailVerification.cs` (makes/checks codes),
`Auth/AuthEndpoints.cs` (`/signup`, `/login`, `/verify`, `/resend`, and password reset),
`database/04_email_codes_and_faster_saves.sql` (`EmailCodes`),
and `database/08_password_reset.sql` (`PasswordResetCodes`).

Before using password reset on an existing database, run `database\08_password_reset.sql`.
The request endpoint always gives the same response whether an account exists or not; the
password reset page also uses the configured SMTP service, and send failures are recorded
in the server log without revealing registered addresses.

---

## What you need (and what you should NOT share)

You need a Gmail account to send from. A new one just for the app is best, for
example `legatus.app.yourteam@gmail.com`.

You do **not** give anyone your normal Gmail password, and you never paste it into the
project. You create a separate **App Password** (16 letters) that only works for sending
mail, and you can delete it any time. Keep it out of chats, screenshots and git.

### Step 1: turn on 2-Step Verification (required for App Passwords)

1. Sign in to the Gmail account → https://myaccount.google.com/security
2. **2-Step Verification** → turn it on (phone number or authenticator app).

### Step 2: create an App Password

1. Go to https://myaccount.google.com/apppasswords
2. App name: `Legatus` → **Create**.
3. Google shows 16 letters like `abcd efgh ijkl mnop`. Copy them; you can type them with
   or without spaces. Google shows them **only once**.

If the page says "The setting you are looking for is not available", 2-Step Verification
is off, or it's a work/school account whose admin disabled App Passwords. Use a personal
Gmail.

### Step 3: save the settings on your PC

Run these in PowerShell (any folder; `--project` points to the server):

```powershell
dotnet user-secrets set "Email:UserName" "legatus.app.yourteam@gmail.com" --project "E:\University\Semester 2\OOP\Project\Legatus\src\Legatus.Server"
```

```powershell
dotnet user-secrets set "Email:Password" "abcdefghijklmnop" --project "E:\University\Semester 2\OOP\Project\Legatus\src\Legatus.Server"
```

```powershell
dotnet user-secrets set "Email:From" "Legatus <legatus.app.yourteam@gmail.com>" --project "E:\University\Semester 2\OOP\Project\Legatus\src\Legatus.Server"
```

`Email:Host` (`smtp.gmail.com`) and `Email:Port` (`587`) are already in
`appsettings.json`. The `From` address must be the same Gmail account (Gmail rewrites
other senders).

These are stored outside the project in
`%APPDATA%\Microsoft\UserSecrets\legatus-server-7d2c1f0e\secrets.json`, so they can
never be committed to git by accident.

### Step 4: restart the server and test

1. In the server window press `Ctrl+C`, then `dotnet run` again.
2. Open the app → **Get started** → sign up with an email you can read.
3. The code arrives within a few seconds (check **Spam** the first time and mark it
   "Not spam").
4. If it fails, the app says "We couldn't send the email", and the server window shows
   the real reason (see the table below).

To check which settings are saved (this prints the values, so don't share the output):

```powershell
dotnet user-secrets list --project "E:\University\Semester 2\OOP\Project\Legatus\src\Legatus.Server"
```

To remove a setting: `dotnet user-secrets remove "Email:Password" --project ...`

---

## Does anything expire?

| Thing | Expires? |
|---|---|
| Gmail App Password | **No.** It keeps working until you delete it, change the Google account's password, or turn off 2-Step Verification. Then make a new one and run the `Email:Password` command again. |
| Gmail sending limit | About **500 emails per day** for a normal Gmail account. Plenty for a class project. |
| Groq / Gemini / OpenRouter keys | Don't expire by themselves. Free tiers have per-minute/per-day limits. They stop if you delete them in the provider's dashboard. |
| User secrets on this PC | Never. They stay until you remove them. On a **new PC** you must set them again. |
| Your Claude Code / Claude Pro subscription | **Has nothing to do with the app.** Legatus runs on your PC with .NET and SQL Server. It doesn't use Claude Code at all. The Claude *API* key (`Ai:Claude:ApiKey`) is a separate, pay-as-you-go thing from console.anthropic.com, and it's optional. |

---

## Errors when sending

The server window shows `Could not send the code to ...` followed by the reason.

| Message contains | Meaning | Fix |
|---|---|---|
| `5.7.0 Authentication Required` / `535 5.7.8 Username and Password not accepted` | Wrong user name or password, or you used your normal password | Use the **App Password**, and the full Gmail address as `Email:UserName` |
| `5.7.9 Application-specific password required` | 2-Step Verification is on but a normal password was given | Create an App Password (step 2) |
| `The operation has timed out` / `Unable to connect` | Port 587 is blocked (some university/office networks block SMTP) | Try another network (e.g. phone hotspot) |
| `Email is not set up` | Production mode and the `Email` settings are empty | Set them as environment variables (see [PRODUCTION.md](PRODUCTION.md)) |
| `Mailbox unavailable` / `550` | The recipient address doesn't exist | Use a real address |

## Another mail provider

Any SMTP service with STARTTLS on port 587 works (Outlook: `smtp.office365.com`, Brevo,
Mailgun, SendGrid...). Set `Email:Host`, `Email:UserName`, `Email:Password`,
`Email:From`. Port 465 (implicit SSL) is **not** supported by .NET's `SmtpClient`, so
use 587.
