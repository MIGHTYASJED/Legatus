/* =====================================================================
   04 · Email codes and faster saves
   Run after 01, 02 and 03. Safe to run on a database that already has data:
   it only adds what is missing.
   ===================================================================== */

USE Legatus;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ---------- Email verification ---------- */

-- NULL until the user types the 6-digit code from their email (or signs in with Google).
IF COL_LENGTH('dbo.Users', 'EmailVerifiedAt') IS NULL
BEGIN
    ALTER TABLE dbo.Users ADD EmailVerifiedAt DATETIME2(0) NULL;

    -- Accounts made before email codes existed count as verified.
    -- (EXEC because the new column does not exist yet when this batch is compiled.)
    EXEC (N'UPDATE dbo.Users SET EmailVerifiedAt = CreatedAt;');
END
GO

-- The latest code sent to each unverified user. The code itself is never stored, only its hash.
IF OBJECT_ID(N'dbo.EmailCodes', N'U') IS NULL
CREATE TABLE dbo.EmailCodes
(
    UserId     INT           NOT NULL CONSTRAINT PK_EmailCodes PRIMARY KEY
                             CONSTRAINT FK_EmailCodes_Users REFERENCES dbo.Users (UserId) ON DELETE CASCADE,
    CodeHash   NVARCHAR(200) NOT NULL,
    Attempts   INT           NOT NULL CONSTRAINT DF_EmailCodes_Attempts DEFAULT (0),
    SentAt     DATETIME2(0)  NOT NULL,
    ExpiresAt  DATETIME2(0)  NOT NULL
);
GO

/* ---------------------------------------------------------------------
   usp_SaveEmailCode: stores a new code for a user, replacing the old one,
   but only if the old one was sent at least @ResendSeconds ago.
   Returns one row: Saved = 1 if the code was stored, 0 if it is too soon.
   The code is valid for 10 minutes. UPDLOCK + SERIALIZABLE make the check
   and the write one step, so two requests at the same moment can't both
   store (and email) a code.
   --------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE dbo.usp_SaveEmailCode
    @UserId        INT,
    @CodeHash      NVARCHAR(200),
    @ResendSeconds INT = 0
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @Saved BIT = 0;

    BEGIN TRANSACTION;

        UPDATE dbo.EmailCodes WITH (UPDLOCK, SERIALIZABLE)
        SET CodeHash = @CodeHash, Attempts = 0,
            SentAt = SYSUTCDATETIME(), ExpiresAt = DATEADD(MINUTE, 10, SYSUTCDATETIME())
        WHERE UserId = @UserId AND SentAt <= DATEADD(SECOND, -@ResendSeconds, SYSUTCDATETIME());

        IF @@ROWCOUNT > 0
            SET @Saved = 1;
        ELSE IF NOT EXISTS (SELECT 1 FROM dbo.EmailCodes WITH (UPDLOCK, SERIALIZABLE) WHERE UserId = @UserId)
        BEGIN
            INSERT INTO dbo.EmailCodes (UserId, CodeHash, SentAt, ExpiresAt)
            VALUES (@UserId, @CodeHash, SYSUTCDATETIME(), DATEADD(MINUTE, 10, SYSUTCDATETIME()));
            SET @Saved = 1;
        END;

    COMMIT TRANSACTION;

    SELECT @Saved AS Saved;
END;
GO

/* ---------- Faster saves ----------
   A SHA-256 hash of each row's JSON (keys sorted) as the app last sent it. When a save
   arrives, rows whose hash has not changed are skipped, so only new or
   edited agents, projects, chats and messages are written.
   NULL (older rows) simply means "write it once more". */

IF COL_LENGTH('dbo.Agents', 'RowHash') IS NULL
    ALTER TABLE dbo.Agents ADD RowHash BINARY(32) NULL;

IF COL_LENGTH('dbo.Projects', 'RowHash') IS NULL
    ALTER TABLE dbo.Projects ADD RowHash BINARY(32) NULL;

IF COL_LENGTH('dbo.Chats', 'RowHash') IS NULL
    ALTER TABLE dbo.Chats ADD RowHash BINARY(32) NULL;

IF COL_LENGTH('dbo.Messages', 'RowHash') IS NULL
    ALTER TABLE dbo.Messages ADD RowHash BINARY(32) NULL;
GO

/* ---------- Indexes on foreign keys used for lookups ----------
   Deleting an agent or a project looks up these columns (and SQL Server checks the
   NO ACTION foreign keys). Without an index that means scanning every user's rows. */

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ChatAgents_AgentId')
    CREATE INDEX IX_ChatAgents_AgentId ON dbo.ChatAgents (AgentId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ProjectRoster_AgentId')
    CREATE INDEX IX_ProjectRoster_AgentId ON dbo.ProjectRoster (AgentId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_UserDefaultRoster_AgentId')
    CREATE INDEX IX_UserDefaultRoster_AgentId ON dbo.UserDefaultRoster (AgentId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Chats_ProjectId')
    CREATE INDEX IX_Chats_ProjectId ON dbo.Chats (ProjectId);
GO
