/* =====================================================================
   02 · Tables
   Everything a user owns hangs off Users.UserId.
   "Position" columns keep the order the app shows things in.
   "Extra" columns hold small, rarely-used fields as JSON so the app can
   grow without a schema change every time (checked with ISJSON).
   ===================================================================== */

USE Legatus;
GO

-- Required for the filtered index below (sqlcmd turns QUOTED_IDENTIFIER off by default).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ---------- People ---------- */

CREATE TABLE dbo.Users
(
    UserId        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
    Email         NVARCHAR(256)     NOT NULL CONSTRAINT UQ_Users_Email UNIQUE,
    FullName      NVARCHAR(400)     NOT NULL,
    PasswordHash  NVARCHAR(200)     NOT NULL,
    PlanName      NVARCHAR(20)      NOT NULL CONSTRAINT DF_Users_PlanName DEFAULT (N'Free'),
    CreatedAt     DATETIME2(0)      NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT (SYSUTCDATETIME()),
    LastLoginAt   DATETIME2(0)      NULL
);

CREATE TABLE dbo.UserSettings
(
    UserId          INT           NOT NULL CONSTRAINT PK_UserSettings PRIMARY KEY
                                  CONSTRAINT FK_UserSettings_Users REFERENCES dbo.Users (UserId) ON DELETE CASCADE,
    Brand           NVARCHAR(40)  NOT NULL CONSTRAINT DF_UserSettings_Brand DEFAULT (N'Legatus'),
    Theme           VARCHAR(5)    NOT NULL CONSTRAINT DF_UserSettings_Theme DEFAULT ('light')
                                  CONSTRAINT CK_UserSettings_Theme CHECK (Theme IN ('light', 'dark')),
    MemoryMode      VARCHAR(5)    NOT NULL CONSTRAINT DF_UserSettings_MemoryMode DEFAULT ('smart')
                                  CONSTRAINT CK_UserSettings_MemoryMode CHECK (MemoryMode IN ('smart', 'total')),
    Onboarded       BIT           NOT NULL CONSTRAINT DF_UserSettings_Onboarded DEFAULT (0),
    CurrentChatKey  NVARCHAR(400) NULL,
    StateSavedAt    DATETIME2(3)  NULL,      -- NULL until the app has saved this user's data once
    Extra           NVARCHAR(MAX) NULL CONSTRAINT CK_UserSettings_Extra CHECK (Extra IS NULL OR ISJSON(Extra) = 1)
);

-- Long-term facts the council remembers about the user ("aboutYou" in the app).
CREATE TABLE dbo.AboutUserFacts
(
    UserId    INT           NOT NULL CONSTRAINT FK_AboutUserFacts_Users REFERENCES dbo.Users (UserId) ON DELETE CASCADE,
    Position  INT           NOT NULL,
    FactText  NVARCHAR(MAX) NOT NULL,
    CONSTRAINT PK_AboutUserFacts PRIMARY KEY (UserId, Position)
);

/* ---------- Agents ---------- */

CREATE TABLE dbo.Agents
(
    AgentId       INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Agents PRIMARY KEY,
    UserId        INT           NOT NULL CONSTRAINT FK_Agents_Users REFERENCES dbo.Users (UserId) ON DELETE CASCADE,
    AgentKey      NVARCHAR(400) NOT NULL,   -- the id the app uses, e.g. 'athena' (custom agents: name + 3 letters)
    Position      INT           NOT NULL,
    Name          NVARCHAR(400) NOT NULL,
    Role          NVARCHAR(400) NULL,
    IsModerator   BIT           NOT NULL CONSTRAINT DF_Agents_IsModerator DEFAULT (0),
    Color         NVARCHAR(20)  NULL,
    Mark          NVARCHAR(20)  NULL,
    Voice         NVARCHAR(20)  NULL,
    Blurb         NVARCHAR(MAX) NULL,
    Instructions  NVARCHAR(MAX) NULL,
    Temper        NVARCHAR(20)  NULL,
    Creativity    NVARCHAR(20)  NULL,
    ReplyLength   NVARCHAR(20)  NULL,
    ModelName     NVARCHAR(60)  NULL,
    Extra         NVARCHAR(MAX) NULL CONSTRAINT CK_Agents_Extra CHECK (Extra IS NULL OR ISJSON(Extra) = 1),
    CONSTRAINT UQ_Agents_UserKey UNIQUE (UserId, AgentKey)
);

-- Every user has exactly one Moderator. A filtered unique index enforces "at most one".
CREATE UNIQUE INDEX UX_Agents_OneModeratorPerUser ON dbo.Agents (UserId) WHERE IsModerator = 1;

CREATE TABLE dbo.AgentTools
(
    AgentId   INT           NOT NULL CONSTRAINT FK_AgentTools_Agents REFERENCES dbo.Agents (AgentId) ON DELETE CASCADE,
    Position  INT           NOT NULL,
    ToolName  NVARCHAR(100) NOT NULL,
    CONSTRAINT PK_AgentTools PRIMARY KEY (AgentId, Position)
);

-- Each agent's own notes from earlier chats.
CREATE TABLE dbo.AgentMemory
(
    AgentId   INT           NOT NULL CONSTRAINT FK_AgentMemory_Agents REFERENCES dbo.Agents (AgentId) ON DELETE CASCADE,
    Position  INT           NOT NULL,
    NoteText  NVARCHAR(MAX) NOT NULL,
    CONSTRAINT PK_AgentMemory PRIMARY KEY (AgentId, Position)
);

-- The council a new chat starts with.
-- AgentId uses NO ACTION (not CASCADE): SQL Server does not allow two cascade paths
-- from Users to the same table. The app deletes these rows itself before deleting agents.
CREATE TABLE dbo.UserDefaultRoster
(
    UserId    INT NOT NULL CONSTRAINT FK_UserDefaultRoster_Users  REFERENCES dbo.Users (UserId) ON DELETE CASCADE,
    Position  INT NOT NULL,
    AgentId   INT NOT NULL CONSTRAINT FK_UserDefaultRoster_Agents REFERENCES dbo.Agents (AgentId),
    CONSTRAINT PK_UserDefaultRoster PRIMARY KEY (UserId, Position)
);

/* ---------- Projects ---------- */

CREATE TABLE dbo.Projects
(
    ProjectId     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Projects PRIMARY KEY,
    UserId        INT           NOT NULL CONSTRAINT FK_Projects_Users REFERENCES dbo.Users (UserId) ON DELETE CASCADE,
    ProjectKey    NVARCHAR(400) NOT NULL,
    Position      INT           NOT NULL,
    Name          NVARCHAR(MAX) NOT NULL,
    Description   NVARCHAR(MAX) NULL,
    Instructions  NVARCHAR(MAX) NULL,
    MemoryMode    VARCHAR(5)    NULL CONSTRAINT CK_Projects_MemoryMode CHECK (MemoryMode IN ('smart', 'total')),
    UpdatedAt     DATETIME2(3)  NULL,
    Extra         NVARCHAR(MAX) NULL CONSTRAINT CK_Projects_Extra CHECK (Extra IS NULL OR ISJSON(Extra) = 1),
    CONSTRAINT UQ_Projects_UserKey UNIQUE (UserId, ProjectKey)
);

CREATE TABLE dbo.ProjectRoster
(
    ProjectId  INT NOT NULL CONSTRAINT FK_ProjectRoster_Projects REFERENCES dbo.Projects (ProjectId) ON DELETE CASCADE,
    Position   INT NOT NULL,
    AgentId    INT NOT NULL CONSTRAINT FK_ProjectRoster_Agents REFERENCES dbo.Agents (AgentId),
    CONSTRAINT PK_ProjectRoster PRIMARY KEY (ProjectId, Position)
);

-- Text files every agent in the project can read.
CREATE TABLE dbo.ProjectFiles
(
    ProjectId  INT           NOT NULL CONSTRAINT FK_ProjectFiles_Projects REFERENCES dbo.Projects (ProjectId) ON DELETE CASCADE,
    Position   INT           NOT NULL,
    FileName   NVARCHAR(MAX) NOT NULL,
    SizeText   NVARCHAR(40)  NULL,      -- as the app shows it, e.g. '12 KB'
    Content    NVARCHAR(MAX) NULL,
    Extra      NVARCHAR(MAX) NULL CONSTRAINT CK_ProjectFiles_Extra CHECK (Extra IS NULL OR ISJSON(Extra) = 1),
    CONSTRAINT PK_ProjectFiles PRIMARY KEY (ProjectId, Position)
);

/* ---------- Chats ---------- */

CREATE TABLE dbo.Chats
(
    ChatId          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Chats PRIMARY KEY,
    UserId          INT           NOT NULL CONSTRAINT FK_Chats_Users REFERENCES dbo.Users (UserId) ON DELETE CASCADE,
    ChatKey         NVARCHAR(400) NOT NULL,
    Position        INT           NOT NULL,
    ProjectId       INT           NULL CONSTRAINT FK_Chats_Projects REFERENCES dbo.Projects (ProjectId),
    Title           NVARCHAR(MAX) NULL,
    Mode            NVARCHAR(20)  NULL,       -- auto, quick, all, debate
    Rounds          INT           NULL,
    Chatty          NVARCHAR(20)  NULL,       -- quiet, balanced, lively
    Starred         BIT           NOT NULL CONSTRAINT DF_Chats_Starred DEFAULT (0),
    MemoryMode      VARCHAR(5)    NULL CONSTRAINT CK_Chats_MemoryMode CHECK (MemoryMode IN ('smart', 'total')),
    Summary         NVARCHAR(MAX) NULL,       -- the running summary used by Smart recall
    SummarisedUpTo  INT           NULL,
    UpdatedAt       DATETIME2(3)  NULL,
    Extra           NVARCHAR(MAX) NULL CONSTRAINT CK_Chats_Extra CHECK (Extra IS NULL OR ISJSON(Extra) = 1),
    CONSTRAINT UQ_Chats_UserKey UNIQUE (UserId, ChatKey)
);

CREATE TABLE dbo.ChatAgents
(
    ChatId    INT NOT NULL CONSTRAINT FK_ChatAgents_Chats  REFERENCES dbo.Chats (ChatId) ON DELETE CASCADE,
    Position  INT NOT NULL,
    AgentId   INT NOT NULL CONSTRAINT FK_ChatAgents_Agents REFERENCES dbo.Agents (AgentId),
    CONSTRAINT PK_ChatAgents PRIMARY KEY (ChatId, Position)
);

-- Notes pinned in one chat.
CREATE TABLE dbo.ChatMemory
(
    ChatId    INT           NOT NULL CONSTRAINT FK_ChatMemory_Chats REFERENCES dbo.Chats (ChatId) ON DELETE CASCADE,
    Position  INT           NOT NULL,
    NoteText  NVARCHAR(MAX) NOT NULL,
    CONSTRAINT PK_ChatMemory PRIMARY KEY (ChatId, Position)
);

CREATE TABLE dbo.Messages
(
    MessageId    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Messages PRIMARY KEY,
    ChatId       INT           NOT NULL CONSTRAINT FK_Messages_Chats REFERENCES dbo.Chats (ChatId) ON DELETE CASCADE,
    Position     INT           NOT NULL,
    MessageKey   NVARCHAR(400) NULL,
    MessageType  VARCHAR(10)   NOT NULL
                 CONSTRAINT CK_Messages_Type CHECK (MessageType IN ('user', 'agent', 'note', 'verdict', 'sys', 'perm')),
    AgentKey     NVARCHAR(400) NULL,          -- who spoke (agent messages)
    Body         NVARCHAR(MAX) NULL,
    GroupKey     NVARCHAR(400) NULL,          -- debate group this message belongs to
    ReplyToKey   NVARCHAR(400) NULL,          -- agent this message answers
    Relation     VARCHAR(20)   NULL,          -- pushes_back, builds_on
    Stance       VARCHAR(20)   NULL,          -- agree, conditional, disagree
    SentAt       DATETIME2(3)  NULL,
    Extra        NVARCHAR(MAX) NULL CONSTRAINT CK_Messages_Extra CHECK (Extra IS NULL OR ISJSON(Extra) = 1),
    CONSTRAINT UQ_Messages_ChatPosition UNIQUE (ChatId, Position)
);

-- One row per agent in a debate verdict.
CREATE TABLE dbo.MessageVotes
(
    MessageId  INT           NOT NULL CONSTRAINT FK_MessageVotes_Messages REFERENCES dbo.Messages (MessageId) ON DELETE CASCADE,
    Position   INT           NOT NULL,
    AgentKey   NVARCHAR(400) NULL,
    Stance     VARCHAR(20)   NULL,
    Reason     NVARCHAR(MAX) NULL,
    CONSTRAINT PK_MessageVotes PRIMARY KEY (MessageId, Position)
);

-- Files attached to a user message. Images are not stored (only their name and size).
CREATE TABLE dbo.MessageFiles
(
    MessageId  INT           NOT NULL CONSTRAINT FK_MessageFiles_Messages REFERENCES dbo.Messages (MessageId) ON DELETE CASCADE,
    Position   INT           NOT NULL,
    FileName   NVARCHAR(MAX) NOT NULL,
    SizeText   NVARCHAR(40)  NULL,      -- as the app shows it, e.g. '12 KB'
    Kind       NVARCHAR(20)  NULL,
    Content    NVARCHAR(MAX) NULL,
    CONSTRAINT PK_MessageFiles PRIMARY KEY (MessageId, Position)
);

/* ---------- AI usage log (for troubleshooting) ---------- */

CREATE TABLE dbo.AiCalls
(
    AiCallId    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AiCalls PRIMARY KEY,
    UserId      INT            NOT NULL CONSTRAINT FK_AiCalls_Users REFERENCES dbo.Users (UserId) ON DELETE CASCADE,
    Provider    NVARCHAR(20)   NOT NULL,
    ModelName   NVARCHAR(60)   NOT NULL,
    Tier        NVARCHAR(10)   NOT NULL,
    Succeeded   BIT            NOT NULL,
    DurationMs  INT            NOT NULL,
    ErrorText   NVARCHAR(1000) NULL,
    CalledAt    DATETIME2(0)   NOT NULL CONSTRAINT DF_AiCalls_CalledAt DEFAULT (SYSUTCDATETIME())
);

CREATE INDEX IX_AiCalls_User_CalledAt ON dbo.AiCalls (UserId, CalledAt);
GO
