/* =====================================================================
   Legatus — script 05: vector memory (meaning search)
   Run after 01–04. Safe to run again: it only adds what is missing.

   SQL Server 2025 (version 17+) stores embeddings in its native VECTOR
   type and ranks them with VECTOR_DISTANCE. SQL Server 2016–2022 stores
   the vectors as JSON and the app ranks them in C#. Older versions keep
   using keyword recall.

   Each memory text is turned into 768 numbers (an "embedding") by Google's
   embedding model, and stored under the SHA-256 hash of the text. Texts
   with a similar meaning get vectors that point in a similar direction.
   The text itself is not stored here, only its hash and its vector.
   ===================================================================== */

USE Legatus;
GO

DECLARE @ProductMajorVersion INT = CAST(SERVERPROPERTY('ProductMajorVersion') AS INT);

IF @ProductMajorVersion < 13
BEGIN
    PRINT 'SQL Server 2016 or newer is needed for vector caching. Legatus will use keyword recall.';
END
ELSE IF @ProductMajorVersion < 17
BEGIN
    -- OPENJSON needs database compatibility level 130 or newer.
    IF (SELECT compatibility_level FROM sys.databases WHERE name = 'Legatus') < 130
        EXEC (N'ALTER DATABASE Legatus SET COMPATIBILITY_LEVEL = 130;');

    IF OBJECT_ID('dbo.MemoryEmbeddingsJson', 'U') IS NULL
        EXEC (N'
        CREATE TABLE dbo.MemoryEmbeddingsJson
        (
            Model         NVARCHAR(100) NOT NULL,
            TextHash      BINARY(32)    NOT NULL,
            EmbeddingJson NVARCHAR(MAX) NOT NULL,
            CreatedAt     DATETIME2(0)  NOT NULL CONSTRAINT DF_MemoryEmbeddingsJson_CreatedAt DEFAULT (SYSUTCDATETIME()),
            CONSTRAINT PK_MemoryEmbeddingsJson PRIMARY KEY (Model, TextHash),
            CONSTRAINT CK_MemoryEmbeddingsJson_ValidJson CHECK (ISJSON(EmbeddingJson) = 1)
        );');

    PRINT 'JSON-backed vector memory is ready. Legatus ranks vectors in the application.';
END
ELSE
BEGIN
    -- The VECTOR type needs database compatibility level 170.
    IF (SELECT compatibility_level FROM sys.databases WHERE name = 'Legatus') < 170
        EXEC (N'ALTER DATABASE Legatus SET COMPATIBILITY_LEVEL = 170;');

    IF OBJECT_ID('dbo.MemoryEmbeddings', 'U') IS NULL
        EXEC (N'
        CREATE TABLE dbo.MemoryEmbeddings
        (
            Model      NVARCHAR(100) NOT NULL,
            TextHash   BINARY(32)    NOT NULL,
            Embedding  VECTOR(768)   NOT NULL,
            CreatedAt  DATETIME2(0)  NOT NULL CONSTRAINT DF_MemoryEmbeddings_CreatedAt DEFAULT (SYSUTCDATETIME()),
            CONSTRAINT PK_MemoryEmbeddings PRIMARY KEY (Model, TextHash)
        );');

    PRINT 'Native vector memory is ready.';
END
GO
