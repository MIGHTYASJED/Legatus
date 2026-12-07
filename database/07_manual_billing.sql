/* =====================================================================
   07 · Manual billing requests
   Run after 06_admin_controls.sql. Safe to run again.
   ===================================================================== */

USE Legatus;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.BillingRequests', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.BillingRequests
    (
        BillingRequestId   BIGINT IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_BillingRequests PRIMARY KEY,
        UserId             INT NOT NULL
            CONSTRAINT FK_BillingRequests_Users REFERENCES dbo.Users (UserId) ON DELETE CASCADE,
        PlanName           NVARCHAR(20) NOT NULL
            CONSTRAINT CK_BillingRequests_Plan CHECK (PlanName IN (N'Pro', N'Ultra')),
        TransactionReference NVARCHAR(100) NULL,
        Evidence            VARBINARY(MAX) NOT NULL,
        EvidenceContentType VARCHAR(30) NOT NULL
            CONSTRAINT CK_BillingRequests_EvidenceType
                CHECK (EvidenceContentType IN ('image/jpeg', 'image/png', 'image/webp')),
        Status              NVARCHAR(20) NOT NULL
            CONSTRAINT DF_BillingRequests_Status DEFAULT (N'Pending')
            CONSTRAINT CK_BillingRequests_Status CHECK (Status IN (N'Pending', N'Approved', N'Rejected')),
        AdminUserId         INT NULL
            CONSTRAINT FK_BillingRequests_Admin
                REFERENCES dbo.Users (UserId),
        AdminNote           NVARCHAR(300) NULL,
        CreatedAt           DATETIME2(0) NOT NULL
            CONSTRAINT DF_BillingRequests_CreatedAt DEFAULT (SYSUTCDATETIME()),
        ReviewedAt          DATETIME2(0) NULL
    );

    CREATE UNIQUE INDEX UX_BillingRequests_OnePendingPerUser
        ON dbo.BillingRequests (UserId)
        WHERE Status = N'Pending';

    CREATE INDEX IX_BillingRequests_Status_CreatedAt
        ON dbo.BillingRequests (Status, CreatedAt DESC);
END;
GO
