# The database

Database name: **`Legatus`** (SQL Server). Created and updated by ten scripts in `database/`:

| Script | Creates |
|---|---|
| `01_create_database.sql` | the database |
| `02_tables.sql` | 17 tables, keys, constraints, 2 indexes |
| `03_triggers_procedures_views.sql` | 1 trigger, 2 stored procedures, 2 views |
| `04_email_codes_and_faster_saves.sql` | `Users.EmailVerifiedAt`, table `EmailCodes`, procedure `usp_SaveEmailCode`, a `RowHash` column on `Agents`, `Projects`, `Chats`, `Messages`, and indexes on the foreign keys `ChatAgents.AgentId`, `ProjectRoster.AgentId`, `UserDefaultRoster.AgentId`, `Chats.ProjectId`. Safe to run again; it only adds what is missing, so it also upgrades an older database. |
| `05_vector_memory.sql` | `MemoryEmbeddingsJson` on SQL Server 2016–2022, or native `MemoryEmbeddings` on SQL Server 2025+. SQL Server versions older than 2016 skip vector caching. |
| `06_admin_controls.sql` | `Users.IsSuspended`, tables `UserDailyUsage`, `ProviderApiKeys`, `AdminAuditLog`, and procedure `usp_TryConsumeDailyUsage`. Safe to run again. |
| `07_manual_billing.sql` | `BillingRequests` for paid-plan requests and screenshot evidence, with one pending request per user. Safe to run again. |
| `08_password_reset.sql` | `PasswordResetCodes` for hashed, expiring password-reset codes. Safe to run again. |
| `09_multi_provider_keys.sql` | `ProviderApiKeyEntries` for encrypted, appendable provider keys. It preserves any legacy `ProviderApiKeys` row and is safe to run again. |
| `10_login_lockout.sql` | `Users.FailedLoginAttempts` for the 13-attempt password lockout. Safe to run again. |

In total: **25 tables, 1 trigger, 4 stored procedures, 2 views** on SQL Server 2016+
(23 tables on older versions without vector caching).

Run `09_multi_provider_keys.sql` after `06_admin_controls.sql`, then run
`10_login_lockout.sql` to add the password-attempt counter. Legacy protected keys are
copied without decrypting them in SQL Server; on server startup the key vault decrypts
each migrated value and replaces its temporary fingerprint with the SHA-256 fingerprint
of the raw key. Undecryptable legacy entries are skipped at runtime rather than stopping
the server.

Scripts 02, 03, 04, 07 and 08 start with `SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON;`. A filtered
index can only be created (and used by INSERT/UPDATE) with these settings on, and
triggers/procedures remember the settings they were created with. SSMS has them on by
default; `sqlcmd` turns `QUOTED_IDENTIFIER` off unless you pass `-I`.

**The idea:** everything a user owns hangs off `Users.UserId`. The app's single JSON
object is split into normal tables (one row per agent, chat, message, vote, note…).
Lists keep their order with a `Position` column. Small or rare fields go into an `Extra`
JSON column so the app can grow without a schema change every time.

**What kind of database is this?** Microsoft SQL Server, a **relational** database:
tables, rows, primary keys, foreign keys, one trigger, stored procedures and views,
queried with T-SQL. It is **also our vector store**: SQL Server 2025+ has a native
`VECTOR` type and `VECTOR_DISTANCE`; SQL Server 2016–2022 stores vectors as JSON and the
app ranks them in C#. Both support memory recall by meaning (tables below). There is **no**
NoSQL store, **no** graph database ("nodes and
edges") and no separate vector product. The agents' memory itself is plain text in
normal tables (`AboutUserFacts`, `AgentMemory`, `ChatMemory`, `Chats.Summary`). See
[AI.md §5](AI.md#5-memory-vector-recall-with-keyword-recall-as-the-fallback).
The server talks to SQL Server through `Microsoft.Data.SqlClient` with parameterised
commands, with no ORM (no Entity Framework). All of it goes through `Data/Database.cs`.

**Where the data lives on disk:** SQL Server keeps the database in two files (`Legatus.mdf`
for data and `Legatus_log.ldf` for the transaction log) in its data folder. The dev PC uses
a local default SQL Server instance. Find the exact file locations on any PC with
`SELECT physical_name FROM sys.master_files WHERE database_id = DB_ID('Legatus');`. You never
open those files directly; use SSMS. To back up: SSMS → right-click **Legatus** → **Tasks
→ Back Up…**.

**The browser also keeps a copy** of the signed-in user's state in `localStorage`
(`legatus.v3`) so the page works instantly; the server's tables are the real copy. See
[ARCHITECTURE.md §6](ARCHITECTURE.md#6-how-state-is-saved).

---

## ER overview

```
                                   ┌──────────────┐
                                   │    Users     │ PK UserId
                                   │ Email UNIQUE │
                                   └──────┬───────┘
     ┌──────────────┬───────────────┬─────┴───────┬───────────────────┬─────────────┐
     │1:1           │1:N            │1:N          │1:N                │1:N          │1:N
┌────▼───────┐ ┌────▼──────────┐ ┌──▼─────────┐ ┌─▼──────────────┐ ┌──▼──────┐ ┌────▼─────┐
│UserSettings│ │AboutUserFacts │ │  Agents    │ │UserDefaultRoster│ │Projects │ │ AiCalls  │
│PK=FK UserId│ │PK(UserId,Pos) │ │PK AgentId  │ │PK(UserId,Pos)   │ │PK Proj.Id│ │PK AiCallId│
└────────────┘ └───────────────┘ │UQ(UserId,  │ │FK AgentId ┄┄┄┄┐ │UQ(UserId,│ └──────────┘
                                 │  AgentKey) │ └────────────────┘│ │ ProjKey) │
                                 └─┬───┬───┬──┘                   │ └─┬──────┬─┘
                    ┌──────────────┘   │   └─────────┐            │   │1:N   │1:N
               ┌────▼─────┐      ┌─────▼─────┐       ┊            │ ┌─▼──────────┐ ┌▼────────────┐
               │AgentTools│      │AgentMemory│       ┊◄┄┄┄┄┄┄┄┄┄┄┄┘ │ProjectRoster│ │ProjectFiles │
               │PK(AgentId│      │PK(AgentId,│       ┊◄┄┄┄┄┄┄┄┄┄┄┄┄┄┄│FK AgentId ┄┄│ │PK(ProjectId,│
               │   ,Pos)  │      │    Pos)   │       ┊              └────────────┘ │    Pos)     │
               └──────────┘      └───────────┘       ┊                             └─────────────┘
                                                     ┊       Users 1:N ┌──────────────┐
                                                     ┊                 │    Chats     │ PK ChatId
                                                     ┊   Projects 0..1:N (ProjectId ┄┄ NO ACTION)
                                                     ┊                 │UQ(UserId,ChatKey)│
                                                     ┊                 └──┬────┬────┬─┘
                                                     ┊         ┌──────────┘    │    └────────┐
                                                     ┊   ┌─────▼────┐   ┌──────▼───┐   ┌─────▼──────┐
                                                     └┄┄┄│ChatAgents│   │ChatMemory│   │  Messages  │ PK MessageId
                                                         │FK AgentId│   │PK(ChatId,│   │UQ(ChatId,  │
                                                         └──────────┘   │    Pos)  │   │  Position) │
                                                                        └──────────┘   └──┬──────┬──┘
                                                                                ┌─────────▼──┐ ┌─▼───────────┐
                                                                                │MessageVotes│ │MessageFiles │
                                                                                │PK(MsgId,Pos)│ │PK(MsgId,Pos)│
                                                                                └────────────┘ └─────────────┘

  ───  ON DELETE CASCADE        ┄┄┄  ON DELETE NO ACTION (plain FK; the app deletes those rows itself)
```

In words:

- A **User** has one **UserSettings** row, many **AboutUserFacts**, **Agents**,
  **Projects**, **Chats**, **AiCalls**, and an ordered **UserDefaultRoster** (the
  council a new chat starts with). Until the email is verified it may also have one
  **EmailCodes** row (1:0..1, not drawn above).
- An **Agent** has ordered **AgentTools** and **AgentMemory** notes.
- A **Project** has an ordered **ProjectRoster** (its default council) and **ProjectFiles**.
- A **Chat** may belong to one **Project**. It has ordered **ChatAgents**, **ChatMemory**
  notes and **Messages**.
- A **Message** has **MessageVotes** (only verdicts) and **MessageFiles** (only user messages).
- The three roster tables (`UserDefaultRoster`, `ProjectRoster`, `ChatAgents`) are
  **many-to-many link tables** between Agents and Users/Projects/Chats, *with an order*.

---

## Conventions used everywhere

| Convention | Meaning |
|---|---|
| `...Id INT IDENTITY` | The real primary key, made by SQL Server. Used for all foreign keys. |
| `...Key NVARCHAR(400)` | The app's own text id (`'athena'`, `'c1'`, `'p1'`). Unique **per user** (`UQ_..._UserKey`). Two users can both have an agent `'athena'`. **These are the ids to use from outside.** `AgentId`, `ProjectId` and `ChatId` stay the same; a `MessageId` changes when that message is edited (it is deleted and inserted again). |
| `RowHash BINARY(32)` | On `Agents`, `Projects`, `Chats`, `Messages`: SHA-256 of the row's JSON (keys sorted) at its last save. A save skips rows whose hash hasn't changed. NULL = not hashed yet (written once more on the next save). |
| `Position INT` | 0-based order of the item in its list. Child lists use `(ParentId, Position)` as the primary key. |
| `Extra NVARCHAR(MAX)` | Leftover JSON fields with no column of their own. `CHECK (Extra IS NULL OR ISJSON(Extra) = 1)`. |
| Times | `DATETIME2`, stored in **UTC** (`SYSUTCDATETIME()`). Pakistan time is UTC+5. |
| Constraint names | `PK_`, `FK_`, `UQ_`, `CK_`, `DF_`, `UX_` (unique index), `IX_` (index) — so errors say exactly which rule failed. |

---

## Tables

### People

#### `dbo.Users` — one row per account

| Column | Type | Rules | Meaning |
|---|---|---|---|
| `UserId` | INT IDENTITY | **PK** | Account id. Stored in the sign-in cookie. |
| `Email` | NVARCHAR(256) | NOT NULL, **UNIQUE** (`UQ_Users_Email`) | Always saved trimmed and lower-case. |
| `FullName` | NVARCHAR(400) | NOT NULL | Display name. Can be changed in Settings. |
| `PasswordHash` | NVARCHAR(200) | NOT NULL | `pbkdf2$100000$<salt>$<hash>`. Never the password itself. Accounts made with Google store `google`, which no password matches. |
| `PlanName` | NVARCHAR(20) | NOT NULL, default `'Free'` | Shown under your name; approved payment requests set Pro or Ultra. |
| `IsSuspended` | BIT | NOT NULL, default 0 (script 06) | Suspended or locked accounts cannot sign in or use the API. |
| `FailedLoginAttempts` | INT | NOT NULL, default 0 (script 10) | Consecutive incorrect password attempts; the 13th blocks the account pending admin approval. |
| `CreatedAt` | DATETIME2(0) | default `SYSUTCDATETIME()` | Sign-up time (UTC). |
| `LastLoginAt` | DATETIME2(0) | NULL | Last successful sign-in (UTC). |
| `EmailVerifiedAt` | DATETIME2(0) | NULL (added by script 04) | When the 6-digit code was typed (or Google sign-in). **NULL = not verified**: the account can't sign in yet. |

#### `dbo.EmailCodes` — the latest sign-up code of each unverified user

| Column | Type | Rules | Meaning |
|---|---|---|---|
| `UserId` | INT | **PK and FK** → Users, CASCADE | At most one code per user. |
| `CodeHash` | NVARCHAR(200) | NOT NULL | PBKDF2 hash of the 6 digits (same format as passwords). The code itself is never stored. |
| `Attempts` | INT | default 0 | Wrong tries. At 5 the code stops working. |
| `SentAt` | DATETIME2(0) | NOT NULL | A new code can be asked for 30 seconds after this. |
| `ExpiresAt` | DATETIME2(0) | NOT NULL | `SentAt` + 10 minutes. |

Written by `usp_SaveEmailCode`; the row is deleted once the right code is typed.

#### `dbo.UserSettings` — one row per user (1:1)

| Column | Type | Rules | Meaning (app field) |
|---|---|---|---|
| `UserId` | INT | **PK and FK** → Users, CASCADE | Same id as the user: a 1-to-1 relationship. |
| `Brand` | NVARCHAR(40) | default `'Legatus'` | Product name the user picked (`brand`): Legatus, Aegion, Agilion, Cohort. |
| `Theme` | VARCHAR(5) | `CHECK IN ('light','dark')` | `theme` |
| `MemoryMode` | VARCHAR(5) | `CHECK IN ('smart','total')` | Default memory mode for new chats (`memoryMode`). |
| `Onboarded` | BIT | default 0 | Finished the welcome steps (`onboarded`). |
| `CurrentChatKey` | NVARCHAR(400) | NULL | The chat that was open (`cur`). |
| `StateSavedAt` | DATETIME2(3) | NULL | When the app last saved. **NULL = never saved** → `GET /api/state` answers 204. |
| `Extra` | NVARCHAR(MAX) | ISJSON | Other top-level fields, e.g. `{"v":3,"purpose":"Studying"}`. |

Created together with the user by `usp_CreateUser`.

#### `dbo.AboutUserFacts` — long-term facts about the user ("About you" in Memory)

| Column | Type | Rules | Meaning |
|---|---|---|---|
| `UserId` | INT | FK → Users, CASCADE | Owner |
| `Position` | INT | PK = (`UserId`, `Position`) | Order |
| `FactText` | NVARCHAR(MAX) | NOT NULL | One fact, e.g. "Is building this app as a university semester project…" |

### Agents

#### `dbo.Agents` — the user's agent library

| Column | Type | Rules | Meaning (app field) |
|---|---|---|---|
| `AgentId` | INT IDENTITY | **PK** | |
| `UserId` | INT | FK → Users, CASCADE | Owner |
| `AgentKey` | NVARCHAR(400) | `UQ (UserId, AgentKey)` | App id: `moderator`, `athena`, or for a custom agent its name + 3 random letters, e.g. `ciscox4f` |
| `Position` | INT | | Order in the library |
| `Name` | NVARCHAR(400) | NOT NULL | `name` (one word, so `@Name` works) |
| `Role` | NVARCHAR(400) | | `role`, e.g. Strategist |
| `IsModerator` | BIT | default 0 | `mod` — the chairperson. See the filtered index and trigger below. |
| `Color` | NVARCHAR(20) | | `color`: navy, green, ox, camel, plum, teal (Moderator: ink) |
| `Mark` | NVARCHAR(20) | | `mark`: tri, sq, dia, dot, hex, bar (the small shape on the avatar) |
| `Voice` | NVARCHAR(20) | | `voice`: buttery, airy, glassy, rounded |
| `Blurb` | NVARCHAR(MAX) | | `blurb`, one-line description |
| `Instructions` | NVARCHAR(MAX) | | `instructions` — the agent's personality, goes into every prompt |
| `Temper` | NVARCHAR(20) | | `temper`: gentle, direct, brutal |
| `Creativity` | NVARCHAR(20) | | `creativity`: steady, balanced, inventive |
| `ReplyLength` | NVARCHAR(20) | | `length`: brief, normal, detailed |
| `ModelName` | NVARCHAR(60) | | `model` label: "Claude Haiku 5.5", "Gemini", "Groq" |
| `Extra` | NVARCHAR(MAX) | ISJSON | anything else |

**Filtered unique index** — "at most one Moderator per user":

```sql
CREATE UNIQUE INDEX UX_Agents_OneModeratorPerUser ON dbo.Agents (UserId) WHERE IsModerator = 1;
```

A normal `UNIQUE (UserId)` would allow only *one agent* per user. The `WHERE` makes the
index contain **only Moderator rows**, so uniqueness applies only among them: many normal
agents, one Moderator. Try it in the viva:

```sql
-- Fails with error 2601: Cannot insert duplicate key row ... UX_Agents_OneModeratorPerUser
INSERT INTO dbo.Agents (UserId, AgentKey, Position, Name, IsModerator)
VALUES (1, 'mod2', 99, 'SecondModerator', 1);
```

#### `dbo.AgentTools` — tools switched on for an agent

| Column | Type | Rules | Meaning |
|---|---|---|---|
| `AgentId` | INT | FK → Agents, CASCADE | |
| `Position` | INT | PK = (`AgentId`, `Position`) | |
| `ToolName` | NVARCHAR(100) | NOT NULL | Web search, Read pages, Code runner, Docs, Desktop control, Planner, Memory |

#### `dbo.AgentMemory` — each agent's own notes from earlier chats

| Column | Type | Rules | Meaning |
|---|---|---|---|
| `AgentId` | INT | FK → Agents, CASCADE | |
| `Position` | INT | PK = (`AgentId`, `Position`) | |
| `NoteText` | NVARCHAR(MAX) | NOT NULL | e.g. `In “Who do we launch for first?”: Freelancers, behind a test` (the app keeps the last 30) |

#### `dbo.UserDefaultRoster` — the council every new chat starts with

| Column | Type | Rules | Meaning |
|---|---|---|---|
| `UserId` | INT | FK → Users, CASCADE | |
| `Position` | INT | PK = (`UserId`, `Position`) | |
| `AgentId` | INT | FK → Agents, **NO ACTION** | Which agent |

### Projects

#### `dbo.Projects`

| Column | Type | Rules | Meaning (app field) |
|---|---|---|---|
| `ProjectId` | INT IDENTITY | **PK** | |
| `UserId` | INT | FK → Users, CASCADE | |
| `ProjectKey` | NVARCHAR(400) | `UQ (UserId, ProjectKey)` | `id`, e.g. `p1` |
| `Position` | INT | | order |
| `Name` | NVARCHAR(MAX) | NOT NULL | `name` |
| `Description` | NVARCHAR(MAX) | | `desc` |
| `Instructions` | NVARCHAR(MAX) | | `instructions` every agent in the project follows |
| `MemoryMode` | VARCHAR(5) | NULL or `CHECK IN ('smart','total')` | `memoryMode`; NULL = use the user's default |
| `UpdatedAt` | DATETIME2(3) | | `updated` |
| `Extra` | NVARCHAR(MAX) | ISJSON | anything else |

#### `dbo.ProjectRoster` — the project's default council

| Column | Type | Rules |
|---|---|---|
| `ProjectId` | INT | FK → Projects, CASCADE |
| `Position` | INT | PK = (`ProjectId`, `Position`) |
| `AgentId` | INT | FK → Agents, **NO ACTION** |

#### `dbo.ProjectFiles` — knowledge files every agent in the project reads

| Column | Type | Rules | Meaning |
|---|---|---|---|
| `ProjectId` | INT | FK → Projects, CASCADE | |
| `Position` | INT | PK = (`ProjectId`, `Position`) | |
| `FileName` | NVARCHAR(MAX) | NOT NULL | |
| `SizeText` | NVARCHAR(40) | NULL | The size as the app shows it, e.g. `12 KB` (the app stores sizes as text) |
| `Content` | NVARCHAR(MAX) | NULL | The file's text (the app reads up to 12,000 characters of text files) |
| `Extra` | NVARCHAR(MAX) | ISJSON | anything else |

### Chats

#### `dbo.Chats`

| Column | Type | Rules | Meaning (app field) |
|---|---|---|---|
| `ChatId` | INT IDENTITY | **PK** | |
| `UserId` | INT | FK → Users, CASCADE | |
| `ChatKey` | NVARCHAR(400) | `UQ (UserId, ChatKey)` | `id`, e.g. `c1`, `ck3j9x2a` |
| `Position` | INT | | order in the app's list |
| `ProjectId` | INT | NULL, FK → Projects, **NO ACTION** | `project` (NULL = no project) |
| `Title` | NVARCHAR(MAX) | | `title` |
| `Mode` | NVARCHAR(20) | | `mode`: auto, quick, all, debate |
| `Rounds` | INT | | `rounds` of rebuttal in a debate (1–3) |
| `Chatty` | NVARCHAR(20) | | `chatty`: quiet, balanced, lively |
| `Starred` | BIT | default 0 | `starred` |
| `MemoryMode` | VARCHAR(5) | NULL or `CHECK IN ('smart','total')` | `memoryMode` for this chat; NULL = project/user default |
| `Summary` | NVARCHAR(MAX) | | `summary` — the rolling summary used by Smart recall |
| `SummarisedUpTo` | INT | | `summarisedUpTo` — how many older messages the summary already covers |
| `UpdatedAt` | DATETIME2(3) | | `updated` (sorts Recents) |
| `Extra` | NVARCHAR(MAX) | ISJSON | e.g. `{"groups":{"g1":{"open":false,"settled":true}}}` — which debate groups are collapsed |

#### `dbo.ChatAgents` — who is in the chat

| Column | Type | Rules |
|---|---|---|
| `ChatId` | INT | FK → Chats, CASCADE |
| `Position` | INT | PK = (`ChatId`, `Position`) |
| `AgentId` | INT | FK → Agents, **NO ACTION** |

#### `dbo.ChatMemory` — notes pinned in one chat

| Column | Type | Rules |
|---|---|---|
| `ChatId` | INT | FK → Chats, CASCADE |
| `Position` | INT | PK = (`ChatId`, `Position`) |
| `NoteText` | NVARCHAR(MAX) | NOT NULL |

#### `dbo.Messages`

| Column | Type | Rules | Meaning (app field) |
|---|---|---|---|
| `MessageId` | INT IDENTITY | **PK** | |
| `ChatId` | INT | FK → Chats, CASCADE | |
| `Position` | INT | `UQ (ChatId, Position)` | order in the chat |
| `MessageKey` | NVARCHAR(400) | NULL | `id` |
| `MessageType` | VARCHAR(10) | `CHECK IN ('user','agent','note','verdict','sys','perm')` | `type` — see below |
| `AgentKey` | NVARCHAR(400) | NULL | `agent` — who spoke. **Plain text, not a FK** on purpose: if you delete an agent, its old messages stay (shown as "Removed agent"). |
| `Body` | NVARCHAR(MAX) | | `text` |
| `GroupKey` | NVARCHAR(400) | | `group` — the debate this message belongs to |
| `ReplyToKey` | NVARCHAR(400) | | `replyTo` — the agent this reply answers |
| `Relation` | VARCHAR(20) | | `rel`: `pushes_back` or `builds_on` |
| `Stance` | VARCHAR(20) | | `stance`: agree, conditional, disagree |
| `SentAt` | DATETIME2(3) | | `time` |
| `Extra` | NVARCHAR(MAX) | ISJSON | type-specific fields (below) |

Message types:

| `MessageType` | What it is | Typical `Extra` |
|---|---|---|
| `user` | what you typed (may have files) | — |
| `agent` | an agent's reply | `{"provider":"Claude"}` |
| `note` | a grey Moderator line, e.g. "Debate · Athena, Josh and Andrew · one round…" | — |
| `verdict` | the verdict card | `{"title":"…","summary":"2 agree · …","rec":"…"}` |
| `sys` | a system line: errors with Retry, "Memory updated", "Josh joined the chat" | `{"err":true,"action":"retry","actionLabel":"Retry"}` |
| `perm` | desktop-control permission card | `{"action":"open Notepad on your computer","why":"…","cmd":"desktop.open(\"notepad\")","state":"once"}` |

#### `dbo.MessageVotes` — one row per agent in a verdict

| Column | Type | Rules | Meaning |
|---|---|---|---|
| `MessageId` | INT | FK → Messages, CASCADE | the verdict message |
| `Position` | INT | PK = (`MessageId`, `Position`) | |
| `AgentKey` | NVARCHAR(400) | | who voted |
| `Stance` | VARCHAR(20) | | agree / conditional / disagree |
| `Reason` | NVARCHAR(MAX) | | `why`, max ~14 words |

#### `dbo.MessageFiles` — files attached to a user message

| Column | Type | Rules | Meaning |
|---|---|---|---|
| `MessageId` | INT | FK → Messages, CASCADE | |
| `Position` | INT | PK = (`MessageId`, `Position`) | |
| `FileName` | NVARCHAR(MAX) | NOT NULL | |
| `SizeText` | NVARCHAR(40) | NULL | e.g. `12 KB` |
| `Kind` | NVARCHAR(20) | | `file` or `image` |
| `Content` | NVARCHAR(MAX) | | the file's text, if it was a readable text file |

Images are **not stored** — only their name and kind.


### AI usage log

#### `dbo.AiCalls` — one row per attempt to call an AI provider

| Column | Type | Rules | Meaning |
|---|---|---|---|
| `AiCallId` | INT IDENTITY | **PK** | |
| `UserId` | INT | FK → Users, CASCADE | who asked |
| `Provider` | NVARCHAR(20) | NOT NULL | `Claude`, `Groq`, `Gemini`, `OpenRouter` |
| `ModelName` | NVARCHAR(60) | NOT NULL | the model id actually used |
| `Tier` | NVARCHAR(10) | NOT NULL | `default`, `quick`, or `embed` (vector recall) |
| `Succeeded` | BIT | NOT NULL | 1 = answered |
| `DurationMs` | INT | NOT NULL | how long it took |
| `ErrorText` | NVARCHAR(1000) | NULL | e.g. `Claude answered 401: {...invalid x-api-key...}` |
| `CalledAt` | DATETIME2(0) | default `SYSUTCDATETIME()` | when (UTC) |

Index `IX_AiCalls_User_CalledAt (UserId, CalledAt)` makes "this user's recent calls" fast.
A fallback shows up as two rows: a failed Claude row, then a successful Gemini row.
Mic transcriptions are **not** logged here, and neither are calls you stopped with the Stop button.
The daily plan counter is separate: one `/api/ai/complete` request consumes one daily allowance,
independent of how many provider fallbacks are attempted.

### Admin controls (script 06)

#### `dbo.UserDailyUsage` — per-user daily AI reply requests

| Column | Type | Rules | Meaning |
|---|---|---|---|
| `UserId` | INT | PK part, FK → Users, CASCADE | Account |
| `UsageDate` | DATE | PK part | UTC calendar date |
| `RequestCount` | INT | NOT NULL, default 0, CHECK >= 0 | Accepted chat AI requests that day |

`usp_TryConsumeDailyUsage` locks and increments this row atomically, enforcing the configured
limit even if several requests arrive concurrently. Ultra uses limit 0 to mean unlimited; the
existing per-minute rate limit still applies.

#### `dbo.ProviderApiKeys` — encrypted administrator-managed provider keys

| Column | Type | Rules | Meaning |
|---|---|---|---|
| `ProviderName` | NVARCHAR(30) | PK | Claude, Gemini, Groq or OpenRouter |
| `ProtectedValue` | NVARCHAR(MAX) | NOT NULL | ASP.NET Core Data Protection ciphertext; never returned by the API |
| `UpdatedAt` | DATETIME2(0) | UTC, default current time | Last change |

The Data Protection key ring must persist with the server; losing it makes these ciphertexts
undecryptable.

#### `dbo.AdminAuditLog` — administrator changes

| Column | Type | Rules | Meaning |
|---|---|---|---|
| `AuditId` | BIGINT IDENTITY | PK | |
| `ActorUserId` | INT | FK → Users | Admin who made the change |
| `TargetUserId` | INT | nullable FK → Users, SET NULL on delete | Affected account, if any |
| `Action` | NVARCHAR(60) | NOT NULL | Plan, suspension or provider-key operation |
| `Details` | NVARCHAR(300) | NULL | Non-secret change summary; API keys are never logged |
| `CreatedAt` | DATETIME2(0) | UTC, default current time | |

#### `dbo.BillingRequests` — manual paid-plan review queue

| Column | Type | Rules | Meaning |
|---|---|---|---|
| `BillingRequestId` | BIGINT IDENTITY | PK | |
| `UserId` | INT | FK → Users, CASCADE | Request owner |
| `PlanName` | NVARCHAR(20) | CHECK: Pro or Ultra | Requested plan |
| `TransactionReference` | NVARCHAR(100) | NULL | Optional bank transaction reference |
| `Evidence` | VARBINARY(MAX) | NOT NULL | PNG, JPEG or WebP screenshot (API max 5 MB) |
| `EvidenceContentType` | VARCHAR(30) | CHECK: image/jpeg, image/png or image/webp | Detected image format |
| `Status` | NVARCHAR(20) | Pending, Approved or Rejected | Review state |
| `AdminUserId` | INT | nullable FK → Users, SET NULL on delete | Reviewing admin |
| `AdminNote` | NVARCHAR(300) | NULL | Optional reason returned to the user |
| `CreatedAt`, `ReviewedAt` | DATETIME2(0) | UTC | Submission and review times |

The filtered unique index `UX_BillingRequests_OnePendingPerUser` prevents duplicate pending
requests. Approval, plan activation and the admin audit entry happen in one SQL transaction.

---

### Vector memory (script 05)

#### Vector cache: embeddings for meaning search

SQL Server 2016–2022 uses `MemoryEmbeddingsJson`; SQL Server 2025+ uses
`MemoryEmbeddings`. Both tables cache each text's embedding by its model and SHA-256 hash;
the memory text itself is stored in the regular memory tables, not in this cache.

##### `MemoryEmbeddingsJson` (SQL Server 2016–2022)

| Column | Type | Keys | Meaning |
|---|---|---|---|
| `Model` | NVARCHAR(100) | PK part 1 | Embedding model that made the vector |
| `TextHash` | BINARY(32) | PK part 2 | SHA-256 of the memory text |
| `EmbeddingJson` | NVARCHAR(MAX) | JSON check | The 768 numbers Google returned for that text |
| `CreatedAt` | DATETIME2(0) | default `SYSUTCDATETIME()` | When it was first embedded |

- The application loads cached vectors and computes cosine distance in C#.
- Script 05 creates this table for SQL Server 2016–2022 and raises database compatibility
  to 130 if needed for `OPENJSON`. It is safe to empty; vectors are regenerated on later
  recall.

##### `MemoryEmbeddings` (SQL Server 2025+)

| Column | Type | Keys | Meaning |
|---|---|---|---|
| `Model` | NVARCHAR(100) | PK part 1 | Embedding model that made the vector (e.g. `gemini-embedding-001`) |
| `TextHash` | BINARY(32) | PK part 2 | SHA-256 of the memory text (the text itself is **not** stored here) |
| `Embedding` | VECTOR(768) | | The 768 numbers Google returned for that text |
| `CreatedAt` | DATETIME2(0) | default `SYSUTCDATETIME()` | When it was first embedded |

- No foreign key: it is a **shared cache** keyed by the text's hash, not owned by a user.
  The same note never needs to be embedded twice. Deleting a user leaves vectors behind,
  but they hold no readable text and are only found again by the same text.
- Script 05 creates it on SQL Server 2025+ (`ProductMajorVersion >= 17`) and raises the
  database's compatibility level to 170 if needed. The native table is used only on that
  SQL Server version and later.
- Used by `EmbeddingService` (`Ai/EmbeddingService.cs`):
  ```sql
  SELECT CONVERT(CHAR(64), TextHash, 2),
         VECTOR_DISTANCE('cosine', Embedding, CAST(@Query AS VECTOR(768)))
  FROM dbo.MemoryEmbeddings
  WHERE Model = @Model AND TextHash IN (SELECT CONVERT(BINARY(32), value, 2) FROM OPENJSON(@Hashes));
  ```
  `@Hashes` is a JSON array of hex hashes, and `@Query` the question's vector as JSON text.
- Safe to empty at any time (`DELETE FROM dbo.MemoryEmbeddings;`). Vectors are simply made
  again on the next recall.

---

## Why some foreign keys are `NO ACTION`

SQL Server does **not allow two different cascade paths** from one table to another.
Look at `ChatAgents`:

```
Users ──CASCADE──► Chats  ──CASCADE──► ChatAgents
Users ──CASCADE──► Agents ──CASCADE──► ChatAgents     ✗ second path → error 1785 when creating the table
```

If both were `CASCADE`, deleting a user would reach `ChatAgents` twice, and SQL Server
refuses to create such a design ("may cause cycles or multiple cascade paths"). So one
path must be `NO ACTION`. We chose the **link to Agents**:

| Foreign key | Why NO ACTION |
|---|---|
| `ChatAgents.AgentId → Agents` | second path Users → Agents → ChatAgents |
| `ProjectRoster.AgentId → Agents` | second path Users → Agents → ProjectRoster |
| `UserDefaultRoster.AgentId → Agents` | second path Users → Agents → UserDefaultRoster |
| `Chats.ProjectId → Projects` | second path Users → Projects → Chats |

`NO ACTION` means "refuse to delete the parent while child rows still point to it".
That is why, when the user removes an agent, `StateRepository` first deletes its rows in
`ChatAgents`, `ProjectRoster` and `UserDefaultRoster`, and only then the agent; and when
a project is removed, it first sets `Chats.ProjectId = NULL` for its chats.

---

## Trigger: `trg_Agents_ProtectModerator`

```sql
CREATE OR ALTER TRIGGER dbo.trg_Agents_ProtectModerator
ON dbo.Agents
AFTER DELETE
AS
BEGIN
    SET NOCOUNT ON;
    -- When the whole user is deleted, the Users row is already gone here,
    -- so the JOIN finds nothing and the cascade is allowed.
    IF EXISTS (SELECT 1 FROM deleted AS d
               JOIN dbo.Users AS u ON u.UserId = d.UserId
               WHERE d.IsModerator = 1)
        THROW 50001, 'The Moderator cannot be deleted. It is part of every chat.', 1;
END;
```

**What it does.** After any `DELETE` on `Agents`, it looks at the special `deleted`
table (the rows just removed). If one of them was a Moderator **and its user still
exists**, it raises error **50001**. `THROW` aborts the statement and rolls back the
transaction, so the Moderator comes back as if nothing happened.

**Why the JOIN to Users?** The Moderator *may* disappear together with its account.
When you `DELETE FROM Users`, the cascade deletes the user's agents in the same
statement; inside the trigger the `Users` row is already gone, the `JOIN` finds nothing,
and the delete is allowed.

**Why AFTER and not INSTEAD OF?** An `INSTEAD OF DELETE` trigger would be the natural
"block it before it happens" choice, but SQL Server **does not allow an INSTEAD OF
DELETE trigger on a table that is the target of an `ON DELETE CASCADE` foreign key** —
and `Agents` is (from `Users`). So we use `AFTER DELETE` + `THROW`, which undoes the delete.

Try it:

```sql
DELETE FROM dbo.Agents WHERE AgentKey = 'moderator' AND UserId = 1;
-- Msg 50001: The Moderator cannot be deleted. It is part of every chat.
```

---

## Stored procedures

### `usp_CreateUser (@Email, @FullName, @PasswordHash)`

Inserts the `Users` row and its `UserSettings` row **in one transaction**
(`SET XACT_ABORT ON` so any error rolls back both). Returns the new `UserId` with
`SELECT @UserId AS UserId` (from `SCOPE_IDENTITY()`).

If the email exists, `UQ_Users_Email` raises error **2627**; `UserRepository.CreateAsync`
catches exactly that number and the API answers `409 email_taken`.

```sql
EXEC dbo.usp_CreateUser N'test@example.com', N'Test User', N'pbkdf2$100000$...$...';
```

### `usp_LogAiCall (@UserId, @Provider, @ModelName, @Tier, @Succeeded, @DurationMs, @ErrorText = NULL)`

Inserts one `AiCalls` row. Cuts `ErrorText` to 1,000 characters with `LEFT(...)`.
Called by `AiGateway.LogAsync` after every provider attempt.

### `usp_SaveEmailCode (@UserId, @CodeHash, @ResendSeconds = 0)` — script 04

Stores a new code for the user (attempts back to 0, valid for 10 minutes), replacing the
old one, **but only if the old one was sent at least `@ResendSeconds` ago**. Returns one row,
`Saved` = 1 (stored) or 0 (too soon). Inside one transaction: `UPDATE ... WITH (UPDLOCK,
SERIALIZABLE) ... WHERE SentAt <= now - @ResendSeconds`, and `INSERT` if the user had no row.
The lock hints make "check the 30 s" and "write" one step, so two requests at the same
moment (a double-click on Resend) can't both store and email a code.
Called by `EmailVerification.SendCodeAsync` **before** the email is sent; if sending fails,
the code row is deleted again.

Checking a code (`EmailVerification.CheckCodeAsync`) first counts the try in one statement,
`UPDATE EmailCodes SET Attempts = Attempts + 1 OUTPUT INSERTED.CodeHash WHERE ... Attempts < 5`,
and only then compares the hash, so parallel guesses can't get more than 5 tries.

### `usp_TryConsumeDailyUsage (@UserId, @DailyLimit)` — script 06

Atomically consumes one AI request for the current UTC day. Returns `Allowed = 0` when the
daily limit is already reached. `@DailyLimit = 0` means unlimited while still recording usage.

---

## Views

### `vw_ChatOverview` — one row per chat

`Email`, `ChatKey`, `Title`, `ProjectName` (LEFT JOIN, so chats without a project show
NULL), `Mode`, `MemoryMode`, `MessageCount` (correlated subquery), `UpdatedAt`.

### `vw_AiUsageByDay` — AI calls per user, per day, per provider

`Email`, `CallDate`, `Provider`, `Calls`, `Succeeded` (`SUM(CASE WHEN ...)`),
`AvgDurationMs`. Uses `GROUP BY`. Quick answer to "are my keys working, and how fast?"

---

## How the app's JSON maps to columns

The loader and saver are in `src/Legatus.Server/State/StateRepository.cs`. Fields not
listed go to the row's `Extra` column. Fields starting with `_` are dropped.

| App JSON | Table.Column |
|---|---|
| `brand`, `theme`, `memoryMode`, `onboarded`, `cur` | `UserSettings.Brand`, `.Theme`, `.MemoryMode`, `.Onboarded`, `.CurrentChatKey` |
| `user.name` | `Users.FullName` — only the name can be changed from the app, and only when the saved `user` has an email (so "Reset to the starting demo" never renames the account) |
| `user.email`, `user.plan` | read from `Users.Email`, `Users.PlanName` on load; ignored on save |
| `signed` | not stored (the cookie decides); always `true` on load |
| `v`, `purpose`, … | `UserSettings.Extra` |
| (server time of save) | `UserSettings.StateSavedAt` |
| `aboutYou[i]` | `AboutUserFacts(Position=i).FactText` |
| `agents.<key>` | `Agents` row with `AgentKey=<key>`; `Position` = order in the object |
| agent `name, role, mod, color, mark, voice, blurb, instructions, temper, creativity, length, model` | `Name, Role, IsModerator, Color, Mark, Voice, Blurb, Instructions, Temper, Creativity, ReplyLength, ModelName` |
| agent `tools[i]`, `memory[i]` | `AgentTools.ToolName`, `AgentMemory.NoteText` |
| `defaultRoster[i]` (agent key) | `UserDefaultRoster(Position=i).AgentId` |
| project `id, name, desc, instructions, memoryMode, updated` | `Projects.ProjectKey, Name, Description, Instructions, MemoryMode, UpdatedAt` |
| project `roster[i]` | `ProjectRoster.AgentId` |
| project `files[i] {name, size, text}` | `ProjectFiles.FileName, SizeText, Content` |
| chat `id, project, title, mode, rounds, chatty, starred, memoryMode, summary, summarisedUpTo, updated` | `Chats.ChatKey, ProjectId, Title, Mode, Rounds, Chatty, Starred, MemoryMode, Summary, SummarisedUpTo, UpdatedAt` |
| chat `groups` | `Chats.Extra` |
| chat `agents[i]`, `memory[i]` | `ChatAgents.AgentId`, `ChatMemory.NoteText` |
| message `id, type, agent, text, group, replyTo, rel, stance, time` | `Messages.MessageKey, MessageType, AgentKey, Body, GroupKey, ReplyToKey, Relation, Stance, SentAt` |
| message `provider`, `err`, `action`, `actionLabel`, `title`, `summary`, `rec`, `why`, `cmd`, `state` | `Messages.Extra` |
| message `votes[i] {agent, stance, why}` | `MessageVotes.AgentKey, Stance, Reason` |
| message `files[i] {name, size, kind, text}` | `MessageFiles.FileName, SizeText, Kind, Content` (`url`/`blob` of images are never saved) |

Times: the app uses JavaScript milliseconds since 1 Jan 1970 (`Date.now()`); the server
converts them to UTC `DATETIME2` and back (`JsonFields.TakeTime`, `JsonFields.ToMilliseconds`).

---

## Useful queries for the viva

Run with the `Legatus` database selected (`USE Legatus;`).

```sql
-- 1. All accounts, newest first, with times in Pakistan time (12-hour clock)
SELECT UserId, Email, FullName, PlanName,
       FORMAT(CreatedAt AT TIME ZONE 'UTC' AT TIME ZONE 'Pakistan Standard Time', 'dd MMM yyyy hh:mm tt') AS CreatedPKT,
       FORMAT(LastLoginAt AT TIME ZONE 'UTC' AT TIME ZONE 'Pakistan Standard Time', 'dd MMM yyyy hh:mm tt') AS LastLoginPKT
FROM dbo.Users ORDER BY UserId DESC;

-- 2. A password is never stored in plain text
SELECT Email, PasswordHash FROM dbo.Users;

-- 3. Every chat with its project and message count (view)
SELECT * FROM dbo.vw_ChatOverview ORDER BY Email, UpdatedAt DESC;

-- 4. One chat's conversation in order
SELECT m.Position, m.MessageType, m.AgentKey, LEFT(m.Body, 80) AS Body, m.Relation, m.ReplyToKey, m.Stance
FROM dbo.Messages m JOIN dbo.Chats c ON c.ChatId = m.ChatId
WHERE c.ChatKey = 'c1' AND c.UserId = 1
ORDER BY m.Position;

-- 5. Verdicts and their votes
SELECT c.Title, JSON_VALUE(m.Extra, '$.title') AS Verdict, v.AgentKey, v.Stance, v.Reason
FROM dbo.Messages m
JOIN dbo.Chats c        ON c.ChatId = m.ChatId
JOIN dbo.MessageVotes v ON v.MessageId = m.MessageId
WHERE m.MessageType = 'verdict'
ORDER BY c.Title, v.Position;

-- 6. Which agents are in which chat (many-to-many through ChatAgents)
SELECT c.Title, a.Name, a.Role, ca.Position
FROM dbo.ChatAgents ca
JOIN dbo.Chats  c ON c.ChatId  = ca.ChatId
JOIN dbo.Agents a ON a.AgentId = ca.AgentId
WHERE c.UserId = 1
ORDER BY c.Title, ca.Position;

-- 7. How busy is each agent? (GROUP BY + HAVING)
SELECT m.AgentKey, COUNT(*) AS Replies
FROM dbo.Messages m JOIN dbo.Chats c ON c.ChatId = m.ChatId
WHERE m.MessageType = 'agent' AND c.UserId = 1
GROUP BY m.AgentKey
HAVING COUNT(*) > 0
ORDER BY Replies DESC;

-- 8. Everything the council remembers about a user
SELECT 'About you' AS Kind, FactText AS Note FROM dbo.AboutUserFacts WHERE UserId = 1
UNION ALL
SELECT 'Agent: ' + a.Name, am.NoteText FROM dbo.AgentMemory am JOIN dbo.Agents a ON a.AgentId = am.AgentId WHERE a.UserId = 1
UNION ALL
SELECT 'Chat: ' + c.Title, cm.NoteText FROM dbo.ChatMemory cm JOIN dbo.Chats c ON c.ChatId = cm.ChatId WHERE c.UserId = 1;

-- 9. AI usage by day (view) and the latest errors
SELECT * FROM dbo.vw_AiUsageByDay ORDER BY CallDate DESC, Provider;
SELECT TOP 20 Provider, ModelName, Tier, DurationMs, ErrorText, CalledAt
FROM dbo.AiCalls WHERE Succeeded = 0 ORDER BY AiCallId DESC;

-- 10. Show the constraints working (each one fails on purpose)
INSERT INTO dbo.Agents (UserId, AgentKey, Position, Name, IsModerator) VALUES (1, 'mod2', 99, 'Mod2', 1); -- 2601 filtered unique index
DELETE FROM dbo.Agents WHERE UserId = 1 AND IsModerator = 1;                                             -- 50001 trigger
UPDATE dbo.UserSettings SET Theme = 'blue' WHERE UserId = 1;                                             -- 547 CHECK constraint
UPDATE dbo.Chats SET Extra = 'not json' WHERE UserId = 1;                                                -- 547 CHECK (ISJSON)
EXEC dbo.usp_CreateUser N'<an email that already exists>', N'X', N'x';                                   -- 2627 UNIQUE
```

Replace `1` with your own `UserId` from query 1.
