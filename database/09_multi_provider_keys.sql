/* =====================================================================
   09 · Multiple encrypted API keys per provider
   Run after 06_admin_controls.sql. Safe to run again.
   ===================================================================== */

USE Legatus;
GO

IF OBJECT_ID(N'dbo.ProviderApiKeyEntries', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ProviderApiKeyEntries
    (
        KeyId            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ProviderApiKeyEntries PRIMARY KEY,
        ProviderName     NVARCHAR(32) NOT NULL,
        ProtectedValue   NVARCHAR(MAX) NOT NULL,
        KeyFingerprint   CHAR(64) NOT NULL,
        CreatedAt        DATETIME2 NOT NULL CONSTRAINT DF_ProviderApiKeyEntries_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CreatedByUserId  INT NULL
    );
END;
GO

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.ProviderApiKeyEntries')
      AND name = N'UX_ProviderApiKeyEntries_Provider_Fingerprint'
)
BEGIN
    CREATE UNIQUE INDEX UX_ProviderApiKeyEntries_Provider_Fingerprint
        ON dbo.ProviderApiKeyEntries (ProviderName, KeyFingerprint);
END;
GO

/*
  SQL Server cannot calculate the SHA-256 fingerprint of a Data Protection
  payload's plaintext. Copy a temporary fingerprint so the encrypted legacy
  value is preserved by this migration; ProviderKeyVault decrypts it on startup
  and replaces this value with SHA-256 of the raw key before accepting requests.
*/
IF OBJECT_ID(N'dbo.ProviderApiKeys', N'U') IS NOT NULL
BEGIN
    INSERT INTO dbo.ProviderApiKeyEntries
        (ProviderName, ProtectedValue, KeyFingerprint, CreatedAt, CreatedByUserId)
    SELECT legacy.ProviderName,
           legacy.ProtectedValue,
           CONVERT(CHAR(64), HASHBYTES('SHA2_256', CONVERT(VARBINARY(MAX), legacy.ProtectedValue)), 2),
           CONVERT(DATETIME2, legacy.UpdatedAt),
           NULL
    FROM dbo.ProviderApiKeys AS legacy
    WHERE NOT EXISTS
    (
        SELECT 1
        FROM dbo.ProviderApiKeyEntries AS entry
        WHERE entry.ProviderName = legacy.ProviderName
    );
END;
GO
