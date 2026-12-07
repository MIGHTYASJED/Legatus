/* =====================================================================
   08 · Password reset codes
   Run after 04_email_codes_and_faster_saves.sql. Safe to rerun.
   ===================================================================== */

USE Legatus;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.PasswordResetCodes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PasswordResetCodes
    (
        UserId    INT           NOT NULL CONSTRAINT PK_PasswordResetCodes PRIMARY KEY
                                 CONSTRAINT FK_PasswordResetCodes_Users
                                 REFERENCES dbo.Users (UserId) ON DELETE CASCADE,
        CodeHash  NVARCHAR(200) NOT NULL,
        Attempts  INT           NOT NULL CONSTRAINT DF_PasswordResetCodes_Attempts DEFAULT (0),
        SentAt    DATETIME2(0)  NOT NULL,
        ExpiresAt DATETIME2(0)  NOT NULL
    );
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_SavePasswordResetCode
    @UserId        INT,
    @CodeHash      NVARCHAR(200),
    @ResendSeconds INT = 30
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @Saved BIT = 0;

    BEGIN TRANSACTION;

        UPDATE dbo.PasswordResetCodes WITH (UPDLOCK, SERIALIZABLE)
        SET CodeHash = @CodeHash,
            Attempts = 0,
            SentAt = SYSUTCDATETIME(),
            ExpiresAt = DATEADD(MINUTE, 10, SYSUTCDATETIME())
        WHERE UserId = @UserId
          AND SentAt <= DATEADD(SECOND, -@ResendSeconds, SYSUTCDATETIME());

        IF @@ROWCOUNT > 0
            SET @Saved = 1;
        ELSE IF NOT EXISTS
            (SELECT 1 FROM dbo.PasswordResetCodes WITH (UPDLOCK, SERIALIZABLE) WHERE UserId = @UserId)
        BEGIN
            INSERT INTO dbo.PasswordResetCodes (UserId, CodeHash, SentAt, ExpiresAt)
            VALUES (@UserId, @CodeHash, SYSUTCDATETIME(), DATEADD(MINUTE, 10, SYSUTCDATETIME()));
            SET @Saved = 1;
        END;

    COMMIT TRANSACTION;

    SELECT @Saved AS Saved;
END;
GO
