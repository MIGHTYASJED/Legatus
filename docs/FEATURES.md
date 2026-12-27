# Features

Every user-facing feature, what it does, and how it works end to end: which code runs
and which tables change. `app.js` line numbers are approximate (see
[FILES.md](FILES.md#jsappjs--section-map-prototype-1000-lines)).

**One rule explains all saving:** whenever `app.js` changes anything, it calls `save()`,
which writes the whole state to `localStorage`; `bridge.js` then sends it to
`PUT /api/state`, and `StateRepository.SaveAsync` rewrites the user's rows. So below,
"saved to X" means "ends up in table X on the next save".

---

## Landing page

- **Hero + live demo.** A small animated debate ("Should I raise my rate from $15 to
  $25 an hour?") types itself out — Athena, Josh, then Andrew pushing back — and ends in a
  verdict card. It loops. If Windows has "reduce motion" on, it shows the final state
  without animation. *Code:* `startDemo/stopDemo` (app.js ~213–223). No server involved.
- **How it works / Why it's different / FAQ** sections, smooth-scroll links
  (`data-scroll`).
- **Pricing in PKR or USD.** The PKR/USD switch changes Free/Pro/Ultra between
  Rs 0 / Rs 2,250 / Rs 6,750 and $0 / $8 / $24 per month. *Code:* `PRICES` (~209).
  The display itself does not charge users; paid-plan requests use manual bank transfer and
  administrator review (see **Plans and admin dashboard**).
- **Light/dark toggle** (moon/sun button) works here too.

## Accounts

| Feature | How it works |
|---|---|
| **Sign up** | Form: full name (2+ chars), email, password (8+ chars and a number; the rule chips turn green). `bridge.js` → `POST /api/auth/signup` → `PasswordHasher.Hash` (PBKDF2) → `usp_CreateUser` → rows in **Users** + **UserSettings** (not verified yet) → `EmailVerification.SendCodeAsync` emails a 6-digit code (hash saved in **EmailCodes**). No cookie yet. Errors appear under the password: "An account with this email already exists. Sign in instead." or "Too many attempts. Wait a minute and try again." |
| **"Check your inbox" code** | Type the 6 digits from the email (typing, Backspace and pasting are handled by `app.js`). `bridge.js` → `POST /api/auth/verify` → `EmailVerification.CheckCodeAsync` → `Users.EmailVerifiedAt` set → cookie → onboarding. A code lasts 10 minutes and allows 5 tries; a wrong one shows "That code didn't match…" under the boxes. **Resend code** (after 30 s) → `POST /api/auth/resend`. No SMTP set up (Development)? The code is printed in the server window. |
| **Sign in** | `POST /api/auth/login` → `UserRepository.FindByEmailAsync` + `PasswordHasher.Verify` → `Users.LastLoginAt` updated → cookie → `200 {name}`. Then the bridge loads your data from `GET /api/state` and opens your last chat. Wrong details: "Email or password is incorrect." Never verified: a new code is emailed and the code screen opens. Suspended accounts cannot sign in until reactivated by the admin. |
| **Keep me signed in** | Ticked (default): the cookie lasts 30 days and renews while you use the app. Unticked: it ends when the browser closes. |
| **Show password** | The eye button. |
| **Forgot password?** | Sign-in → **Forgot password?** → enter the account email → type the 6-digit reset code from email and choose a new password. The request response does not reveal whether the address has an account. Codes are hashed, expire after 10 minutes, and allow up to 5 attempts. Requires SMTP in production; see [EMAIL.md](EMAIL.md). |
| **Continue with Google** | With a Google OAuth client set up ([SETUP §4b](SETUP.md#4b-email-codes-and-google-sign-in)): `bridge.js` → `/api/auth/google` → Google → `/signin-google` → `GoogleSignIn.OnCreatingTicketAsync` finds or creates the account by its verified email (`UserRepository.SignInWithGoogleAsync`) → same cookie as a password sign-in → back to your last chat, or onboarding for a new account. Not set up: shows "Google sign-in isn't set up on this server." |
| **Log out** | Your name (bottom-left) → **Log out**. Unsaved changes are sent first, then `POST /api/auth/logout`, then the local copy is deleted from the browser. If that last save failed, the local copy is kept and uploaded after you next sign in to the same account. |
| **Account gone** | If your account no longer exists (deleted, or the database was rebuilt), the server rejects your cookie on the next request and you are asked to sign in again. |
| **Session ended** | If a save gets `401`, you are sent to sign-in; your unsaved changes are kept and uploaded after you sign in again with the same account. |

## Plans and admin dashboard

The configured admin email (`Admin:Email`, default `legatusai.app@gmail.com`) sees an
**Admin** link after signing in. The server independently checks this email on each admin
API request. The dashboard can search users, assign Free/Pro/Ultra, suspend or reactivate
accounts, review AI-call history and changes, and set shared Claude/Gemini/Groq/OpenRouter
keys. Admin-entered keys are encrypted with ASP.NET Core Data Protection, and the API
returns only whether a provider is configured, never its key.

| Plan | Daily `/api/ai/complete` requests | Council roster | Debate rounds |
|---|---:|---|---:|
| Free | 25 | Up to 3 agents plus Moderator | 2 |
| Pro | 1,000 | Unlimited agents | 5 |
| Ultra | Unlimited | Unlimited agents | 5 |

From **Plan & billing** in the account menu, users can see bank-transfer details and submit
one pending Pro/Ultra request with a transaction reference and payment screenshot. The admin
reviews the evidence and approves or rejects the request; approval activates the selected
plan. There is no payment gateway or automatic charge.

Daily limits reset on the UTC calendar day. A chat AI request uses one daily allowance,
including failed attempts; provider fallbacks within that request do not consume additional
allowances. The per-minute AI rate limit still applies. Plan/roster/debate limits are checked
on the server, not just in the UI. Plan assignment is manual.

**Using both Google and password sign-in:** Google-created accounts initially have no local
password. After Google returns to Legatus, the app immediately opens **Set a password**.
Choose one there (no current password is needed); after that either sign-in method opens the
same account. If the Google account already has a password, no setup prompt appears.
Settings also lets users change an existing password after entering the current one.

## Onboarding (`#welcome`)

1. "What brings you here?" — Freelancing, Studying, Building a startup, Writing, Just curious.
   Each picks a starting council (e.g. Studying → Sana, Mira, Andrew).
2. "Pick your council." Click agents on/off. The Moderator is locked on. Picking more than
   three requires the Pro or Ultra plan.
3. **Start your first chat** saves `defaultRoster` (→ **UserDefaultRoster**),
   `onboarded` (→ **UserSettings.Onboarded**) and `purpose` (→ **UserSettings.Extra**).
   **Skip** just sets onboarded.

The purpose also changes the three suggestion buttons on an empty chat.

**Starting data.** Every new account begins with the prototype's sample content: seven
agents (Moderator, Athena, Josh, Andrew, Mira, Zara, Sana), two projects ("Legatus
launch", "Semester project"), three demo chats, and one "about you" fact. You can delete
them. *Code:* `seedAgents`, `seedState` (~38–91).

## Chats

| Feature | How it works | Tables |
|---|---|---|
| **New chat** | Sidebar **New chat** or **Ctrl+Shift+O**. The empty screen greets you by the signed-in user's first name (or "there" if no name is set), shows the council as chips (click to add/remove), and three suggestions. The chat is only created when you send the first message; its title is made from that message (`titleOf`). | Chats, ChatAgents |
| **Sidebar** | **Starred** and **Recents**, newest first. The open chat expands to show its agents, **Memory** and **Chat settings**. A green dot shows a chat whose agents are still talking. | — |
| **Chat menu (⋯)** | Star/Unstar, Rename, Move to project (or "No project"), Delete (with confirmation). Also in the header ⋯ menu, plus "Listen to the last round". | Chats.Starred, .Title, .ProjectId; delete removes the chat and (by cascade) its messages, memory, votes, files |
| **Rename** | Click the title in the header, type, Enter (Esc cancels). | Chats.Title |
| **Add/remove agents** | Header "N agents" button or sidebar **Add agent**. The Moderator can't be removed. A "Josh joined the chat" line is added if the chat has messages. | ChatAgents, Messages (`sys`) |
| **Chat settings** drawer | Name; default mode (Auto/Quick/Everyone/Debate); rounds of rebuttal (1–3); how much the Moderator brings in (Quiet/Balanced/Lively); memory mode; delete. | Chats.Title, .Mode, .Rounds, .Chatty, .MemoryMode |
| **Message actions** | Under each agent reply: **Reply** (puts `@Name` in the box), **Listen**, **Copy**, **Remember** (pins the first sentence to this chat's memory). | ChatMemory |

## Who answers: modes, @mentions and commands

Logic in `runRoom` (app.js ~692–721). The Moderator is never counted as a "member"; it
only chairs.

| You type | What happens |
|---|---|
| plain message, mode **Auto** | `moderatorRoute` asks the AI (quick tier) for JSON `{route: one/all/debate, agents, note}`. "one" for facts and small tasks, "all" when several views help, "debate" for decisions. The Moderator posts a short note ("Josh takes this one."). The chat's **Quiet/Balanced/Lively** setting is given to the Moderator as a hint. |
| plain message, mode **Quick** | Same routing, but forced to **one** agent. |
| plain message, mode **Everyone** | Each member answers once, in turn, and is told not to repeat others. |
| plain message, mode **Debate** | A debate (below). |
| `@Josh …` | Only the mentioned agent(s) answer, in the order mentioned. Typing `@` opens a picker (↑/↓, Enter/Tab, Esc). Picking an agent who isn't in the chat **adds them**. The send button takes that agent's colour. |
| `@all …` / "everyone" / "all of you" | Everyone answers (or a debate, if the chat mode is Debate). |
| `/debate …` | Forces a debate. |
| `/summarize` | The Moderator sums up the chat in 3–5 sentences. |
| `/vote …` | Each member gives a yes/no position in one sentence. |
| `open notepad` (open/launch/start/run + an app name) | A **desktop control** card instead of a reply (see below). |

Typing `/` opens the command picker. **Ctrl+J** jumps to the message box and starts an `@`.

**Without API keys** there is no AI to ask, so Auto uses `heuristicRoute`: words like
"should / which / better / vs" start a debate; "code / sql / database" goes to Josh;
"risk / evidence" to Andrew; "research / data" to Mira; "write / headline" to Zara;
"explain / learn / quiz" to Sana; anything else to Athena.

## Debates and verdicts

*Code:* `debate()` (~722–749). Each turn is one `agentTurn` → one `POST /api/ai/complete`.

1. The Moderator posts a note: "Debate · Athena, Josh and Andrew · one round of rebuttals, then a verdict."
2. **Opening statements** — each member takes a clear side in 2–4 sentences.
3. **Rebuttal rounds** (the chat's *Rounds* setting, 1–3). Each agent must answer ONE
   specific point by name. The speaking order rotates each round.
4. **Verdict.** The Moderator gets the whole debate and returns JSON:
   a title (the decision in ≤ 9 words), one vote per agent (agree / conditional /
   disagree + a short reason), a recommendation and a one-line summary.
5. The **verdict card** shows the title, a coloured split bar (green agree, brass
   conditional, red disagree), the summary ("2 agree · Andrew agrees with conditions"),
   **Positions** (each agent's vote and why), the **Recommendation**, and buttons:
   **Another round** (a sharper round, then a new verdict), **Copy verdict**, **Listen**.
6. When it ends, the debate collapses into one line "3 agents debated · 7 turns" that you
   can click to open again.

**Reply threads.** Every agent reply starts with a hidden meta line the model is asked
to write: `@@ stance=…; reply=<agent>; rel=pushes_back|builds_on`. `parseMeta` removes it
and stores `stance`, `replyTo` and `rel`. The reply then shows
"↳ **Athena** *pushes back*" (red tag) or "*builds on*" (green tag). Clicking it scrolls
to and flashes the message it answers.

*Tables:* agent turns → **Messages** (`agent`, with `GroupKey`, `ReplyToKey`,
`Relation`, `Stance`); the verdict → **Messages** (`verdict`, title/summary/rec in
`Extra`) + **MessageVotes**; collapsed/open state → **Chats.Extra** (`groups`).

Without keys, demo replies are used and the verdict is a generic "Go ahead, behind one
small test" built from each agent's last stance.

## Streaming and the Stop button

Replies appear word by word ("Athena is thinking…" first). While agents talk, the send
button becomes a **Stop** square; **Esc** also stops. Stopping aborts the request; the
partial reply is kept (or "(stopped)" if empty) and "You stopped the room." is added.
*Code:* `stopRun`, `agentTurn`; server side `AiEndpoints.CompleteAsync` uses
`http.RequestAborted`.

## Errors in a chat

If a reply fails, a red system line appears with a button:
- "Too many requests right now — wait a few seconds." → **Retry** (server sent `429 rate_limited`).
- "Athena couldn't answer: Claude answered 401: …" → **Retry** (server sent `502 ai_error`).
- "Something went wrong. …" → **Retry**.
Retry re-runs the room for your last message. Every failed attempt is also in **AiCalls**.

## Files

| Feature | How it works |
|---|---|
| **Attach** | The paperclip, or **drag and drop** files onto the chat (the dock highlights). Chips appear above the box; × removes one. |
| **Text files** | `.txt .md .csv .json .js .ts .cs .sql .html .css .py .xml .yaml .yml .java .cpp .c .h .log` or any `text/*` file under ~400 KB: the first 12,000 characters are read and sent to the agents (the latest message's files in full; older ones as a 600-char preview in Smart recall). |
| **Images** | Shown as a thumbnail in the chat, **but not sent to the AI and not saved**. After a reload only the name remains. |
| **Other files** | Listed by name with "not readable". |

*Tables:* **MessageFiles** (`FileName`, `SizeText` such as "12 KB", `Kind`, `Content`).

## Projects

Sidebar **Projects** → a grid with search.

| Feature | How it works | Tables |
|---|---|---|
| **New project** | Name + optional description. Starts with your default council. | Projects, ProjectRoster |
| **Project page** | A composer to start a chat inside the project, the list of its chats, and a right rail: | |
| · Instructions | **Edit** → text every agent in the project follows (added to every prompt). | Projects.Instructions |
| · Default council | **Edit** → which agents join new chats in this project. | ProjectRoster |
| · Memory | Smart/Total recall for every chat in the project (unless a chat overrides it). | Projects.MemoryMode |
| · Knowledge | **Add file** → text files every agent in the project reads (first 4,000 characters of each go into every prompt). × removes. | ProjectFiles |
| **Delete project** | Its chats stay in Recents, without the project. | Projects; Chats.ProjectId → NULL |
| **Move a chat** | Chat menu → Move to project. | Chats.ProjectId |

## Agents

| Feature | How it works |
|---|---|
| **Library** (`#agents`) | Cards for every agent: role, blurb, "In 3 chats · remembers 2 things". |
| **Profile** (`#agent-<id>`) | Instructions, temperament, creativity, reply length, voice, model label, tools, **what the agent remembers** (× to forget a note), and its chats. **New chat with …**, **Edit**, **Delete**. |
| **Delete** | Not offered for the Moderator, Athena, Josh or Andrew. Deleting removes the agent from every chat and roster; its old messages stay ("Removed agent"). |
| **Editor** (`#new-agent`, `#edit-<id>`) | *Start from* a template (Researcher, Marketer, Code reviewer, Tutor); **Name** (one word, unique, so `@Name` works), **Role**, **Instructions**; **Colour** (navy, racing green, oxblood, camel, plum, slate teal) and **Mark** (shape); under "Personality, tools and model": **Temperament** (gentle/direct/brutal), **Creativity** (steady/balanced/inventive), **Replies** (brief/normal/detailed), **Voice** (plays a sample when clicked), **Model** (Claude/Gemini/Groq), **Tools** (Web search, Read pages, Code runner, Docs, Desktop control). A live preview card updates as you type. |

**What each setting really changes** (honest version):
- **Instructions**, **Temperament** and **Replies length** go into the agent's prompt.
- **Voice** picks the read-aloud voice.
- **Tools:** only **Desktop control** has an effect — it decides which agent asks for
  permission when you say "open …". The other tools are labels.
- **Creativity** and **Model** are saved and shown, but **not used**: every agent goes
  through the same Claude → Groq → Gemini → OpenRouter chain set on the server.

*Tables:* **Agents**, **AgentTools**, **AgentMemory**.

### The Moderator can't be deleted

The Moderator is in every chat, chairs debates and gives verdicts. It is protected three times:
1. The app never offers Delete for it and won't remove it from a chat.
2. The database allows at most one per user (filtered unique index `UX_Agents_OneModeratorPerUser`).
3. The trigger `trg_Agents_ProtectModerator` rolls back any `DELETE` of it (error 50001),
   unless the whole account is being deleted.

## Memory

Open from a chat's sidebar entry or the ⋯ menu → **Memory**.

| Kind | What it is | Table |
|---|---|---|
| **About you** | Facts every agent knows, in every chat. | AboutUserFacts |
| **This chat** | Notes pinned to one chat (also via **Remember** on a message). | ChatMemory |
| **What <agent> remembers** | Each agent's own notes, mostly the positions it took in past debates (last 30 kept). | AgentMemory |
| **Running summary** | A 4–8 sentence summary of the older part of the chat (Smart recall only). | Chats.Summary, Chats.SummarisedUpTo |

You can add notes (About you, This chat) and delete any note with ×.

**Automatic notes.** After each exchange (with keys), `extractMemory` asks the AI (quick
tier) for at most 2 new facts about you, 2 for the chat, and each agent's position. If
anything new is found, a line "Memory updated · 1 new note" with **View** appears.

**Memory by meaning (vector recall).** Before each live reply, `prepareRecall` asks the server
which older messages, "About you" facts and agent notes are closest in meaning to your
question using Gemini embeddings. SQL Server 2025+ ranks the native vectors with
`VECTOR_DISTANCE`; SQL Server 2016–2022 stores vectors as JSON and ranks them in the app.
If that isn't possible, the same picks are made by shared keywords.
Full explanation: [AI.md §5](AI.md#5-memory-vector-recall-with-keyword-recall-as-the-fallback).

**Smart recall vs Total recall** (`memoryBlock`). The drawer shows "About N
tokens per agent turn right now" (prompt length ÷ 4).

| | Smart recall (default) | Total recall |
|---|---|---|
| Conversation | the last 8 messages + up to 4 older messages closest to your question | the whole chat |
| About you | all facts if ≤ 6, else the 4 closest + the first 2 | all |
| Agent's own notes | the 4 closest | all |
| Chat pins | all ("always respect these") | all |
| Summary | yes — updated (quick tier) once 6+ older messages pile up | not used |
| Older attached files | 600-character preview | first 12,000 characters |

The mode can be set **per chat** (drawer or Chat settings), **per project**, or for **new
chats** (Settings). The chat's setting wins, then the project's, then the global one.

## Voice

| Feature | How it works |
|---|---|
| **Listen / read aloud** | Speaker buttons: on a reply, on a verdict, "Listen to the room" in the header (reads the last round), and the ⋯ menu. `bridge.js` uses the browser's `speechSynthesis` — on Windows, the voices installed in **Settings → Time & language → Speech**. Each agent's voice (buttery, airy, glassy, rounded) picks a different English voice and pitch/speed. Click again to stop. No server, no key. |
| **Mic dictation** | The mic button in the composer appears **only if** the server has a Groq key **and** the page is on `localhost` or `https` (browsers only allow the mic on secure pages). Click to record (button highlights), click again to stop. The audio goes to `POST /api/ai/transcribe` → `Transcriber` → Groq Whisper; the text is added to the message box. Works with English, Urdu and many other languages. In the desktop app the mic is allowed automatically; in a browser it asks once. |

## Search and keyboard

### Search (Ctrl+K)

A command palette over **Chats**, **Projects**, **Agents** and **Actions** (New chat, New
agent, New project, Light/Dark mode, Settings). Type to filter, ↑/↓ and Enter to open,
Esc to close. *Code:* `openSearch` (~990).

### Keyboard shortcuts

| Keys | Action |
|---|---|
| **Ctrl+K** | open/close search |
| **Ctrl+Shift+O** | new chat |
| **Ctrl+\\** | hide/show the sidebar |
| **Ctrl+J** | focus the message box and start an `@mention` |
| **Alt+↑ / Alt+↓** | previous / next chat |
| **Enter** / **Shift+Enter** | send / new line |
| **Esc** | close a dialog, popover or drawer; otherwise stop the agents |
| in the @ or / picker: **↑ ↓**, **Enter/Tab**, **Esc** | move, pick, close |

(These work when the app part is open, not on the landing or sign-in pages. A browser may
keep some shortcuts for itself; the desktop app passes them through.)

## Look and settings

| Feature | How it works | Table |
|---|---|---|
| **Theme light/dark** | Moon/sun button anywhere, user menu, Settings or search. | UserSettings.Theme |
| **Settings** (name → Settings) | Your name; appearance; memory for new chats; default council; product name; "Live agents" status; **Reset to the starting demo** (replaces all your agents, chats and projects with the sample data, keeps you signed in; your account name is not changed). | Users.FullName, UserSettings.*, UserDefaultRoster, … |
| **Brand names** | Click the logo (top-left) or Settings → Product name: **Legatus**, **Aegion**, **Agilion**, **Cohort**, each with a one-line meaning. Changes the name everywhere, including the browser tab. | UserSettings.Brand |
| **View the home page** | User menu → **View the home page** shows the public landing page without signing out. If a signed-in user selects **Get started** or **Sign in**, the app returns to their current chat (or onboarding/new chat) instead of showing an account form. | — |
| **Mobile layout** | On narrow windows the sidebar becomes a slide-in menu (☰). | — |

## Desktop control permission card

1. Type something like `open vs code`, `launch chrome`, `start notepad`,
   `open ssms` or `open folder` (pattern: open/launch/start/run + one of VS Code, Visual
   Studio, Chrome, Notepad, Terminal, SSMS, Explorer, folder).
2. Instead of a reply, a card appears: "**Josh** wants to open VS Code on your computer",
   with the reason, the command (`desktop.open("vscode")`) and three buttons:
   **Allow once**, **Allow for this chat**, **Deny**. The agent chosen is the one you
   @mentioned, else the first with the *Desktop control* tool, else the first member.
3. Your choice is saved on the card ("Allowed once · logged") in **Messages** (`perm`,
   choice in `Extra.state`), and the agent posts a short follow-up.
4. **In the desktop app**, Allow really opens the program via `DesktopActions.TryOpen`
   (allow-list only: `vscode`, `visualstudio`, `chrome`, `notepad`, `terminal`, `ssms`,
   `explorer`, `folder`). If the program isn't installed you get "Couldn't open … on this
   computer." **In a normal browser** nothing is opened.

Limits: it can **only open** those apps — no typing, clicking or files. "Allow for this
chat" does not skip future cards; each request asks again. The agent's follow-up text
comes from the prototype's prompt, which still says the action is "simulated".

## Demo mode (no API keys)

When the server has no AI key, `GET /api/ai/status` returns `chat:false`, so the bridge
gives `app.js` no AI. The app then:
- answers with built-in, per-agent **demo replies** that quote your question
  (`demoLine`), typed out word by word;
- routes with the keyword rules above, and builds a generic verdict;
- skips automatic memory notes and summaries;
- still saves everything to SQL Server, and Listen still works.

The red error line also offers **Use demo replies instead** in one prototype case
(`not_granted`), which turns on scripted replies for the session.

---

## Known gaps and prototype texts

These come from the unchanged prototype or are simply not built yet:

- Pricing and billing are not connected to a payment provider. Users can submit manual
  payment requests with a reference and screenshot; an administrator reviews them and
  applies an approved plan. Daily AI request limits and council/debate limits are enforced
  server-side.
- Agent **Model** and **Creativity** settings and most **Tools** have no effect.
- Every reply's tooltip says "via Claude", even when Gemini or Groq answered
  (`AiCalls.Provider` has the truth).
- Chat settings says "In this prototype every reply comes from Claude"; Settings → Live
  agents may say "Will ask for permission…" when no keys are set.
- Images aren't sent to the AI or stored (only their name and size).
- Desktop control only opens apps from the allow-list.
