# HTTP API

The server listens on **http://localhost:5080** (set by `"Urls"` in
`src/Legatus.Server/appsettings.json`). All endpoints are under `/api`. Everything else
is the static web page from `wwwroot` (`/` → `index.html`, `/js/...`, `/css/...`).

| Method | Path | Sign-in needed | Rate limited | Purpose |
|---|---|---|---|---|
| POST | `/api/auth/signup` | no | yes | create an account and email a 6-digit code |
| POST | `/api/auth/verify` | no | yes | check the code, then sign in |
| POST | `/api/auth/resend` | no | yes | email a new code |
| POST | `/api/auth/password-reset/request` | no | yes (`auth`) | request a password-reset code |
| POST | `/api/auth/password-reset/confirm` | no | yes (`auth`) | verify reset code and set a new password |
| POST | `/api/auth/login` | no | yes | sign in |
| POST | `/api/auth/logout` | no | no | sign out |
| GET | `/api/auth/options` | no | no | is Google sign-in set up? |
| GET | `/api/auth/google` | no | no | start "Continue with Google" |
| GET | `/api/auth/me` | **yes** | no | signed-in account details, plan, and whether a password exists |
| PUT | `/api/auth/password` | **yes** | yes (`auth`) | set or change the account password |
| GET | `/api/billing` | **yes** | yes (`billing`) | current plan, bank payment details and request history |
| POST | `/api/billing/requests` | **yes** | yes (`billing`) | submit a Pro/Ultra payment reference and screenshot |
| GET | `/api/admin/summary` | **yes + admin email** | yes (`admin`) | dashboard counts |
| GET | `/api/admin/users?q=...` | **yes + admin email** | yes (`admin`) | search accounts |
| PUT | `/api/admin/users/{userId}/plan` | **yes + admin email** | yes (`admin`) | assign Free, Pro or Ultra |
| GET | `/api/admin/billing/requests` | **yes + admin email** | yes (`admin`) | list pending manual-payment requests |
| GET | `/api/admin/billing/requests/{requestId}/evidence` | **yes + admin email** | yes (`admin`) | view a submitted payment screenshot |
| PUT | `/api/admin/billing/requests/{requestId}` | **yes + admin email** | yes (`admin`) | approve or reject a payment request |
| PUT | `/api/admin/users/{userId}/suspension` | **yes + admin email** | yes (`admin`) | suspend or reactivate an account |
| GET | `/api/admin/usage?days=7` | **yes + admin email** | yes (`admin`) | recent AI provider-call history |
| GET | `/api/admin/audit` | **yes + admin email** | yes (`admin`) | recent admin changes |
| GET | `/api/admin/providers` | **yes + admin email** | yes (`admin`) | provider-key configured status (never key values) |
| PUT | `/api/admin/providers/{provider}` | **yes + admin email** | yes (`admin`) | set an encrypted provider key |
| GET | `/api/state` | **yes** | no | load all of the user's data |
| PUT | `/api/state` | **yes** | no | save all of the user's data |
| GET | `/api/ai/status` | no | no | which AI features have keys |
| POST | `/api/ai/complete` | **yes** | yes (`ai`) | stream an AI reply |
| POST | `/api/ai/transcribe` | **yes** | yes (`ai`) | speech to text |
| POST | `/api/memory/rank` | **yes** | yes (`recall`) | rank memory entries by semantic similarity |

## Common rules

- **Request bodies** are JSON (`Content-Type: application/json`), except `/transcribe`
  and `/billing/requests` (multipart forms). Property names are not case-sensitive (`fullName` = `FullName`).
- **Errors** written by our code always look like:
  ```json
  { "code": "email_taken", "message": "An account with this email already exists. Sign in instead." }
  ```
  `message` is meant for people; `code` is meant for code. Two kinds of errors have **no
  body**: `401` from the sign-in check, and `429` from the rate limiter.
- **Signed in** means the request carries the `legatus.auth` cookie set by signup/login.
  The cookie holds the user id and email. On every request the server checks that a user
  with that id **and** email still exists; if not (account deleted, database rebuilt), the
  cookie is rejected and deleted. Without a valid cookie, protected endpoints answer
  **`401`** with an empty body (no redirect).
- **Rate limits** (in `Program.cs`, fixed one-minute windows; the request over the limit gets **`429`**):
  - `"auth"`: **10 requests per minute per IP address**, shared by signup, login, verify,
    resend, password reset and password changes.
  - `"ai"`: **60 requests per minute per account**, shared by `/api/ai/complete` and
    `/api/ai/transcribe`, so one account can't spend your API credit without limit
    (a 3-agent, 1-round debate is about 8 calls). The page shows "Too many requests
    right now" with a Retry button.
  - `"recall"`: **120 requests per minute per account** for `/api/memory/rank`, so memory
    ranking never uses up the `"ai"` limit.
  - `"admin"`: **120 requests per minute per IP address**, shared by admin routes.
  - `"billing"`: **5 requests per minute per account**, shared by billing routes.
- Payment screenshots must be PNG, JPEG or WebP images no larger than **5 MB**. The server
  checks the image signature and stores the file in SQL Server; only admins can view the
  original evidence. Configure the receiving account with `Billing:BankAccountNumber`.
- **Admin authorization**: a signed-in email must match `Admin:Email` (default
  `legatusai.app@gmail.com`). Other signed-in users receive `403`; unauthenticated
  requests receive `401`. The hidden dashboard link is not an authorization control.
- **Unexpected server errors** (for example SQL Server is down) give **`500`**. In the
  Development environment the response body is an error page with the details, and the
  server window shows the exception.

## Trying it with curl

Windows 10/11 include `curl.exe`. The examples are for **Command Prompt** (cmd). In
PowerShell, type `curl.exe` (not `curl`, which is a different command there) and quoting
works differently — easiest is to put the JSON in a file and use `-d @body.json`.
`-c cookies.txt -b cookies.txt` stores and sends the sign-in cookie.

---

## Auth

### POST `/api/auth/signup`

Creates the user (`usp_CreateUser`) **not verified yet** (`Users.EmailVerifiedAt` is NULL)
and emails a 6-digit code. **No cookie yet**: that comes from `/api/auth/verify`.
If the email belongs to an account that was never verified, that account gets the new name
and password and a new code (nobody has proved they own it yet).

Request:
```json
{ "fullName": "Muhammad Asjed", "email": "asjed@example.com", "password": "secret123" }
```

Rules (same as the form): name at least 2 characters after trimming; email matches
`something@something.something`; password at least 8 characters with at least one digit.
The email is trimmed and lower-cased before saving.

| Status | Body | When |
|---|---|---|
| **204 No Content** | — | created; code emailed (or, with no SMTP set up in Development, printed in the server window) |
| 400 | `{"code":"invalid","message":"Check your name, email and password."}` | a rule failed |
| 409 | `{"code":"email_taken","message":"An account with this email already exists. Sign in instead."}` | a **verified** account has this email |
| 502 | `{"code":"email_failed","message":"We couldn't send the email. Try again in a minute."}` | the SMTP server refused |
| 429 | (empty) | more than 10 auth requests this minute |

```bat
curl -i -c cookies.txt -H "Content-Type: application/json" ^
  -d "{\"fullName\":\"Test User\",\"email\":\"test@example.com\",\"password\":\"secret123\"}" ^
  http://localhost:5080/api/auth/signup
```

### POST `/api/auth/verify`

Checks the 6-digit code. When it is right: `Users.EmailVerifiedAt` is set, the code is
deleted, and the user is signed in with a **persistent** cookie (30 days).
A code lasts 10 minutes and allows 5 tries.

Request:
```json
{ "email": "test@example.com", "code": "123456" }
```

| Status | Body | When |
|---|---|---|
| **200** | `{"name":"Test User"}` | verified; `Set-Cookie: legatus.auth=...` |
| 400 | `{"code":"wrong_code", ...}` | wrong code (counts as a try) |
| 400 | `{"code":"code_expired", ...}` | older than 10 minutes, or 5 wrong tries — ask for a new one |
| 400 | `{"code":"no_account", ...}` | no account with this email |
| 409 | `{"code":"already_verified", ...}` | already verified — sign in instead |
| 429 | (empty) | rate limit |

```bat
curl -i -c cookies.txt -H "Content-Type: application/json" ^
  -d "{\"email\":\"test@example.com\",\"code\":\"123456\"}" http://localhost:5080/api/auth/verify
```

### POST `/api/auth/resend`

Emails a new code (the old one stops working). Request: `{ "email": "test@example.com" }`.

| Status | Body | When |
|---|---|---|
| **204** | — | sent — or there is no unverified account with this email (the answer is the same, on purpose) |
| 429 | `{"code":"too_soon", ...}` | a code was sent less than 30 seconds ago |
| 502 | `{"code":"email_failed", ...}` | the SMTP server refused |

### POST `/api/auth/password-reset/request`

Request: `{ "email": "test@example.com" }`. Sends a six-digit reset code for a verified,
active account. The response is **204** whether or not an eligible account exists, so the
endpoint does not reveal registered addresses. A code is valid for 10 minutes and allows
five attempts. The rate limiter applies; SMTP must be configured to deliver the message.

### POST `/api/auth/password-reset/confirm`

Request:
```json
{ "email": "test@example.com", "code": "123456", "newPassword": "NewPass123" }
```

Returns **204** after a successful reset. Invalid email, code, expiry, attempt count, account
status or password requirements return `400 invalid_reset` or `400 invalid_reset_code`.
The new password must be at least eight characters and include a number. The code is consumed
after a successful reset; sign in using the new password.

### POST `/api/auth/login`

Request:
```json
{ "email": "asjed@example.com", "password": "secret123", "keepSignedIn": true }
```

`keepSignedIn: false` (or missing) gives a cookie that ends when the browser closes.

| Status | Body | When |
|---|---|---|
| **200** | `{"name":"Muhammad Asjed"}` (the account's `FullName`) | signed in; `LastLoginAt` updated; `Set-Cookie` |
| 401 | `{"code":"wrong_password","message":"Email or password is incorrect. If you created this account with Google, sign in with Google first, then set a password from your profile menu → Settings."}` | unknown email **or** wrong password (same answer on purpose). Google-only users can set a password after signing in with Google. |
| 403 | `{"code":"not_verified","message":"Verify your email first. We sent you a code."}` | right password, but the email was never verified; a new code was emailed (unless one was sent in the last 30 seconds) |
| 502 | `{"code":"email_failed", ...}` | not verified, and the SMTP server refused |
| 429 | (empty) | rate limit |

```bat
curl -i -c cookies.txt -H "Content-Type: application/json" ^
  -d "{\"email\":\"test@example.com\",\"password\":\"secret123\",\"keepSignedIn\":true}" ^
  http://localhost:5080/api/auth/login
```

### POST `/api/auth/logout`

No body. Always **204**; clears the cookie. Not rate limited.

```bat
curl -i -b cookies.txt -c cookies.txt -X POST http://localhost:5080/api/auth/logout
```

### GET `/api/auth/options`

`{"google":true}` when `Authentication:Google:ClientId` and `ClientSecret` are set, else
`{"google":false}`. The page uses it to decide what "Continue with Google" does.

### GET `/api/auth/google`

Open it in the browser (it is a redirect, not for curl). It sends the browser to Google;
Google sends it back to `/signin-google` (handled by ASP.NET Core's Google handler and
`Auth/GoogleSignIn.cs`), which finds or creates the account by email, marks it verified,
sets the same cookie as a password sign-in (persistent) and redirects to `/?signin=google`.
If sign-in fails or is cancelled, it redirects to `/?signin=google_failed#login`.
When Google isn't set up, it just redirects to `/#login`.

### GET `/api/auth/me`

Returns the signed-in account's name, email, plan, administrator flag, `hasPassword` flag,
and current daily AI usage information. `401` if not signed in. The page uses `hasPassword`
after Google sign-in to immediately prompt Google-only accounts to set a password.

### PUT `/api/auth/password`

Requires the signed-in account's cookie. Request:

```json
{ "currentPassword": "", "newPassword": "NewPass123" }
```

For Google-only accounts, `currentPassword` may be empty; the authenticated Google session
proves control of the account. Accounts that already have a password must supply it. New
passwords must be at least 8 characters and contain a number. Returns `204` on success,
`400` for invalid input/current password, and `401` if the session is not valid.

---

## Admin

All `/api/admin/*` routes require a valid sign-in and the allowlisted `Admin:Email`.
The server enforces this independently on every route.

| Route | Request | Result |
|---|---|---|
| `GET /api/admin/summary` | — | User, active/suspended, signup-today and AI-request-today counts |
| `GET /api/admin/users?q=term` | Optional `q`, max 100 characters | Up to 200 matching account rows, including plan, suspension and today's usage |
| `PUT /api/admin/users/{userId}/plan` | `{"plan":"Pro"}` | `204`; valid plans are `Free`, `Pro`, `Ultra` |
| `GET /api/admin/billing/requests` | — | Pending payment requests and user details |
| `GET /api/admin/billing/requests/{requestId}/evidence` | — | Screenshot bytes; admin-only |
| `PUT /api/admin/billing/requests/{requestId}` | `{"approved":true,"note":null}` | `204`; approval applies the requested plan, rejection leaves the plan unchanged |
| `PUT /api/admin/users/{userId}/suspension` | `{"suspended":true}` | `204`; admin cannot suspend their own account |
| `GET /api/admin/usage?days=7` | Optional `days`, 1–90 (default 7) | Up to 200 recent provider-call rows |
| `GET /api/admin/audit` | — | Up to 100 recent admin changes |
| `GET /api/admin/providers` | — | Provider names and configured status only; never returns secret values |
| `PUT /api/admin/providers/{provider}` | `{"apiKey":"..."}` | `204`; provider is Claude, Gemini, Groq or OpenRouter. Empty key clears the override. |

Payment approvals/rejections, plan changes, suspension changes, and provider-key updates are recorded in the admin audit
log. Provider-key overrides are encrypted using ASP.NET Core Data Protection before they
are stored; retain the Data Protection key ring so the server can decrypt them after restart.
Users submit a payment screenshot from **Plan & billing** in their account menu. One pending
request is allowed per user; a rejected request can be resubmitted. The dashboard's **Payments**
tab is available from the sidebar after signing in as the configured admin.

`GET /api/billing` returns the signed-in user's current plan and request history plus the
configured bank account number. `POST /api/billing/requests` accepts multipart fields `plan`
(`Pro` or `Ultra`), optional `transactionReference` (up to 100 characters), and required
`evidence` (PNG, JPEG or WebP, up to 5 MB).

---

## State

### GET `/api/state`

Returns the user's whole app state, rebuilt from the tables by `StateRepository.LoadAsync`.

| Status | Body | When |
|---|---|---|
| **200** | the state JSON (`application/json`) | the app has saved at least once |
| **204** | — | signed in, but nothing saved yet (`UserSettings.StateSavedAt` is NULL) |
| 401 | (empty) | not signed in |

Example (shortened):
```json
{
  "v": 3, "purpose": "Studying",
  "signed": true, "brand": "Legatus", "theme": "light", "memoryMode": "smart", "onboarded": true,
  "cur": "c1",
  "user": { "name": "Test User", "email": "test@example.com", "plan": "Free" },
  "aboutYou": ["Is building this app as a university semester project ..."],
  "agents": {
    "moderator": { "id": "moderator", "name": "Moderator", "role": "Keeps order", "mod": true,
                   "color": "ink", "mark": "dot", "voice": "buttery", "temper": "direct",
                   "tools": ["Planner", "Memory"], "memory": [] },
    "athena": { "id": "athena", "name": "Athena", "role": "Strategist", "...": "..." }
  },
  "defaultRoster": ["moderator", "athena", "josh", "andrew"],
  "projects": [ { "id": "p1", "name": "Legatus launch", "roster": ["moderator", "athena"], "files": [], "updated": 1764316800000 } ],
  "chats": [ { "id": "c1", "project": "p1", "title": "Who do we launch for first?", "mode": "auto",
               "agents": ["moderator", "athena", "josh", "andrew"], "memory": [], "groups": {},
               "messages": [ { "id": "m1", "type": "user", "text": "...", "time": 1764316800000, "files": [] } ] } ]
}
```

Times are JavaScript milliseconds since 1 January 1970 (UTC).

```bat
curl -b cookies.txt http://localhost:5080/api/state
```

### PUT `/api/state`

Saves the whole state in one transaction. The server compares it with what it has and
writes **only new, changed and removed rows** (see
[ARCHITECTURE.md §6](ARCHITECTURE.md#6-how-state-is-saved)). The body must be a JSON
**object** in the same shape as above. `signed`, `user.email` and `user.plan` are
ignored; `user.name` updates `Users.FullName`. Unknown fields are kept in `Extra` columns.

| Status | Body | When |
|---|---|---|
| **204** | — | saved; `UserSettings.StateSavedAt` set to now |
| 400 | — | body is missing or not a JSON object |
| 401 | (empty) | not signed in |
| 500 | error details (Development) | a database rule failed — for example error **50001** (the state has no Moderator), **2601** (two Moderators), **547** (a CHECK such as theme not light/dark), **2628** (a value too long for its column). Nothing is changed. |

```bat
curl -b cookies.txt -o state.json http://localhost:5080/api/state
:: edit state.json, then:
curl -i -b cookies.txt -X PUT -H "Content-Type: application/json" -d @state.json http://localhost:5080/api/state
```

The request size limit is the ASP.NET Core default (about 28.6 MB).

`user.name` is written to `Users.FullName` only when the saved `user` also has an
`email`. ("Reset to the starting demo" saves the demo user with an empty email, so it
doesn't rename the account.) File sizes are saved as text (`"12 KB"`) in `SizeText`.

---

## AI

### GET `/api/ai/status`

No sign-in needed. Tells the page what is configured. `chat` is true if **any** of
Claude/Groq/Gemini/OpenRouter has both a key and a model; `transcribe` is true if Groq has a key
and a `TranscribeModel`; `memory` is true if vector recall can be tried (Gemini key +
`Ai:EmbeddingModel`).

```json
{ "chat": true, "transcribe": false, "memory": true }
```

```bat
curl http://localhost:5080/api/ai/status
```

### POST `/api/memory/rank`

Sign-in required, rate limit `"recall"` (120 per minute per account). **Vector recall**: for each list of memory texts, returns
the positions of the `k` texts closest in meaning to `query` (embeddings + SQL Server
`VECTOR_DISTANCE`), in their original order. Used by `bridge.js` (`window.legatusRecall`).

Request:
```json
{ "query": "what workout routine should I follow?",
  "k": 2,
  "lists": { "mine": ["studies data science", "lifts weights at the gym", "likes Punjabi music"] } }
```

Response `200`:
```json
{ "lists": { "mine": [1] } }
```

| Status | `code` | When |
|---|---|---|
| 400 | `invalid` | empty query, `k` not 1–10, more than 5 lists or 500 texts |
| 401 | | not signed in |
| 429 | | over 120 recall calls/min |
| 503 | `not_configured` | no Gemini key or `EmbeddingModel` is empty |
| 503 | `unavailable` | Google failed, vector-cache table missing, timeout… (logged; the page then uses keyword recall) |

```bat
curl -b cookies.txt -H "Content-Type: application/json" -d "{\"query\":\"gym plan\",\"k\":1,\"lists\":{\"mine\":[\"lifts weights\",\"likes music\"]}}" http://localhost:5080/api/memory/rank
```

### POST `/api/ai/complete`

Sends one prompt through the fallback chain **Claude → Groq → Gemini → OpenRouter** (only providers
with keys) and **streams** the reply back.

Request:
```json
{ "prompt": "Say hello in five words.", "tier": "default" }
```

- `prompt` — the full text to send (the app builds long prompts with personality,
  memory and conversation). Sent to the provider as one user message.
- `tier` — `"quick"` uses each provider's `QuickModel` (or `Model` if empty); anything
  else (or missing) means `"default"` and uses `Model`.
- Reply length is capped by `Ai:MaxTokens` (2048, including the model's thinking).

Success: **200**, `Content-Type: text/plain; charset=utf-8`, `Cache-Control: no-cache`.
The body is the reply text, sent in pieces as they arrive (plain chunked text — not SSE
to the browser). There is no JSON wrapper.

| Status | Body | When |
|---|---|---|
| **200** | streamed text | some provider answered |
| 401 | (empty) | not signed in |
| 429 | (empty) | more than 60 AI calls this minute from this account (our own limit) |
| 429 | `{"code":"rate_limited","message":"Claude answered 429: ..."}` | the last provider tried was rate-limited and none answered |
| 502 | `{"code":"ai_error","message":"Gemini answered 404: ..."}` | every configured provider failed (bad key, wrong model name, network…) |
| 502 | `{"code":"ai_error","message":"No AI provider is configured. Add an API key in appsettings.json."}` | no keys at all |

Behaviour to know:
- Each attempt is written to **`AiCalls`** (provider, model, tier, success, duration, error).
- If a provider fails **after** sending some text, the stream simply ends there (status
  is already 200; no fallback, no error body). The failure is still logged.
- If the client disconnects (the Stop button), the provider call is cancelled and no
  `AiCalls` row is written for it.
- Each provider call times out after 2 minutes.

```bat
curl -N -b cookies.txt -H "Content-Type: application/json" ^
  -d "{\"prompt\":\"Say hello in five words.\",\"tier\":\"quick\"}" ^
  http://localhost:5080/api/ai/complete
```

(`-N` turns off curl's buffering so you see the text arrive.)

### POST `/api/ai/transcribe`

Speech to text with Groq Whisper (`Ai:Groq:TranscribeModel`).

Request: `multipart/form-data` with one file field named **`audio`** (the app sends
`speech.webm`, recorded by the browser's `MediaRecorder`). Antiforgery checks are
switched off for this endpoint, because the app has no antiforgery tokens; the cookie's
`SameSite=Lax` setting already stops other websites from posting with it.

| Status | Body | When |
|---|---|---|
| **200** | `{"text":"what you said"}` | done |
| 400 | — | no `audio` file in the form |
| 401 | (empty) | not signed in |
| 429 | (empty) | more than 60 AI calls this minute from this account |
| 503 | `{"code":"not_configured","message":"Add a Groq API key to use the microphone."}` | no Groq key / transcribe model |
| 502 | `{"code":"ai_error","message":"Transcription failed: ..."}` | Groq answered with an error |

```bat
curl -b cookies.txt -F "audio=@C:\Users\you\Desktop\hello.webm" http://localhost:5080/api/ai/transcribe
```

Transcriptions are not logged in `AiCalls`.
