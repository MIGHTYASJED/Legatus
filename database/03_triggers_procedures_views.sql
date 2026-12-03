/* =====================================================================
   03 · Trigger, stored procedures and views
   ===================================================================== */

USE Legatus;
GO

-- Triggers and procedures remember these settings from the moment they are created.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ---------------------------------------------------------------------
   Trigger: the Moderator can never be deleted.
   It may only disappear together with its user (account deletion).
   AFTER (not INSTEAD OF) because Agents is the target of a cascading
   delete from Users, and SQL Server forbids INSTEAD OF DELETE there.
   --------------------------------------------------------------------- */
CREATE OR ALTER TRIGGER dbo.trg_Agents_ProtectModerator
ON dbo.Agents
AFTER DELETE
AS
BEGIN
    SET NOCOUNT ON;

    -- When the whole user is deleted, the Users row is already gone here,
    -- so the JOIN finds nothing and the cascade is allowed.
    IF EXISTS (SELECT 1
               FROM deleted AS d
               JOIN dbo.Users AS u ON u.UserId = d.UserId
               WHERE d.IsModerator = 1)
    BEGIN
        THROW 50001, 'The Moderator cannot be deleted. It is part of every chat.', 1;
    END
END;
GO

/* ---------------------------------------------------------------------
   usp_CreateUser: adds a user and their settings row in one transaction.
   Returns the new UserId. Raises error 2627 if the email is taken.
   --------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE dbo.usp_CreateUser
    @Email        NVARCHAR(256),
    @FullName     NVARCHAR(400),
    @PasswordHash NVARCHAR(200)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRANSACTION;

        INSERT INTO dbo.Users (Email, FullName, PasswordHash)
        VALUES (@Email, @FullName, @PasswordHash);

        DECLARE @UserId INT = SCOPE_IDENTITY();

        INSERT INTO dbo.UserSettings (UserId) VALUES (@UserId);

    COMMIT TRANSACTION;

    SELECT @UserId AS UserId;
END;
GO

/* ---------------------------------------------------------------------
   usp_LogAiCall: one row per call to Claude, Gemini or Groq.
   --------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE dbo.usp_LogAiCall
    @UserId     INT,
    @Provider   NVARCHAR(20),
    @ModelName  NVARCHAR(60),
    @Tier       NVARCHAR(10),
    @Succeeded  BIT,
    @DurationMs INT,
    @ErrorText  NVARCHAR(1000) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO dbo.AiCalls (UserId, Provider, ModelName, Tier, Succeeded, DurationMs, ErrorText)
    VALUES (@UserId, @Provider, @ModelName, @Tier, @Succeeded, @DurationMs, LEFT(@ErrorText, 1000));
END;
GO

/* ---------------------------------------------------------------------
   Views for checking data by hand (see docs/TROUBLESHOOTING.md)
   --------------------------------------------------------------------- */

-- One row per chat: who owns it, which project, how many messages.
CREATE OR ALTER VIEW dbo.vw_ChatOverview
AS
SELECT
    u.Email,
    c.ChatKey,
    c.Title,
    p.Name                                   AS ProjectName,
    c.Mode,
    c.MemoryMode,
    (SELECT COUNT(*) FROM dbo.Messages AS m WHERE m.ChatId = c.ChatId) AS MessageCount,
    c.UpdatedAt
FROM dbo.Chats AS c
JOIN dbo.Users AS u         ON u.UserId = c.UserId
LEFT JOIN dbo.Projects AS p ON p.ProjectId = c.ProjectId;
GO

-- AI calls per user, per day, per provider: are keys working, and how fast?
CREATE OR ALTER VIEW dbo.vw_AiUsageByDay
AS
SELECT
    u.Email,
    CAST(a.CalledAt AS DATE)                              AS CallDate,
    a.Provider,
    COUNT(*)                                              AS Calls,
    SUM(CASE WHEN a.Succeeded = 1 THEN 1 ELSE 0 END)      AS Succeeded,
    AVG(a.DurationMs)                                     AS AvgDurationMs
FROM dbo.AiCalls AS a
JOIN dbo.Users AS u ON u.UserId = a.UserId
GROUP BY u.Email, CAST(a.CalledAt AS DATE), a.Provider;
GO
