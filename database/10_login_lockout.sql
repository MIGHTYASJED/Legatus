/* =====================================================================
   10 · Password login lockout
   Run after 06_admin_controls.sql. Safe to run again.
   ===================================================================== */

USE Legatus;
GO

IF COL_LENGTH('dbo.Users', 'FailedLoginAttempts') IS NULL
    ALTER TABLE dbo.Users ADD FailedLoginAttempts INT NOT NULL
        CONSTRAINT DF_Users_FailedLoginAttempts DEFAULT (0);
GO
