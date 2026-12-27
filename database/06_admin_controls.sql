/* =====================================================================
   06 · Admin controls, provider keys, and daily AI usage
   Run after 01 through 05. Safe to run again.
   ===================================================================== */

USE Legatus;
GO

IF COL_LENGTH('dbo.Users', 'IsSuspended') IS NULL
    ALTER TABLE dbo.Users ADD IsSuspended BIT NOT NULL
        CONSTRAINT DF_Users_IsSuspended DEFAULT (0);
GO

IF OBJECT_ID(N'dbo.UserDailyUsage', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.UserDailyUsage
    (
        UserId       INT  NOT NULL CONSTRAINT FK_UserDailyUsage_Users
                          REFERENCES dbo.Users (UserId) ON DELETE CASCADE,
        UsageDate    DATE NOT NULL,
        RequestCount INT  NOT NULL CONSTRAINT DF_UserDailyUsage_RequestCount DEFAULT (0),
        CONSTRAINT PK_UserDailyUsage PRIMARY KEY (UserId, UsageDate),
        CONSTRAINT CK_UserDailyUsage_RequestCount CHECK (RequestCount >= 0)
    );
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_TryConsumeDailyUsage
    @UserId     INT,
    @DailyLimit INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @UsageDate DATE = CONVERT(DATE, SYSUTCDATETIME());
    DECLARE @Allowed BIT = 0;

    BEGIN TRANSACTION;

    UPDATE dbo.UserDailyUsage WITH (UPDLOCK, SERIALIZABLE)
    SET RequestCount = RequestCount + 1
    WHERE UserId = @UserId
      AND UsageDate = @UsageDate
      AND (@DailyLimit = 0 OR RequestCount < @DailyLimit);

    IF @@ROWCOUNT > 0
        SET @Allowed = 1;
    ELSE IF NOT EXISTS
    (
        SELECT 1
        FROM dbo.UserDailyUsage WITH (UPDLOCK, SERIALIZABLE)
        WHERE UserId = @UserId AND UsageDate = @UsageDate
    )
    BEGIN
        INSERT INTO dbo.UserDailyUsage (UserId, UsageDate, RequestCount)
        VALUES (@UserId, @UsageDate, 1);
        SET @Allowed = 1;
    END;

    COMMIT TRANSACTION;
    SELECT @Allowed AS Allowed;
END;
GO

IF OBJECT_ID(N'dbo.ProviderApiKeys', N'U') IS NULL
BEGIN
    -- Legacy single-key table; database/09_multi_provider_keys.sql migrates its
    -- protected value into the appendable provider-key entries table.
    CREATE TABLE dbo.ProviderApiKeys
    (
        ProviderName   NVARCHAR(32)  NOT NULL CONSTRAINT PK_ProviderApiKeys PRIMARY KEY,
        ProtectedValue NVARCHAR(MAX) NOT NULL,
        UpdatedAt      DATETIME2(0)  NOT NULL
            CONSTRAINT DF_ProviderApiKeys_UpdatedAt DEFAULT (SYSUTCDATETIME())
    );
END;
GO

IF OBJECT_ID(N'dbo.AdminAuditLog', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AdminAuditLog
    (
        AuditId      BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AdminAuditLog PRIMARY KEY,
        ActorUserId  INT NOT NULL CONSTRAINT FK_AdminAuditLog_Actor
                         REFERENCES dbo.Users (UserId),
        TargetUserId INT NULL CONSTRAINT FK_AdminAuditLog_Target
                         REFERENCES dbo.Users (UserId) ON DELETE SET NULL,
        Action       NVARCHAR(60) NOT NULL,
        Details      NVARCHAR(300) NULL,
        CreatedAt    DATETIME2(0) NOT NULL
            CONSTRAINT DF_AdminAuditLog_CreatedAt DEFAULT (SYSUTCDATETIME())
    );

    CREATE INDEX IX_AdminAuditLog_CreatedAt ON dbo.AdminAuditLog (CreatedAt DESC);
END;
GO
