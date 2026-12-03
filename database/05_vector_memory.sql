/* =====================================================================
   Legatus — script 05: vector memory (meaning search)
   Run after 01–04. Safe to run again: it only adds what is missing.

   Needs SQL Server 2025 (version 17) or newer, which has the VECTOR
   data type and the VECTOR_DISTANCE function. On an older SQL Server this
   script only prints a message: the app then keeps using keyword recall.

   MemoryEmbeddings is a cache. Each memory text is turned into 768 numbers
   (an "embedding") by Google's embedding model once, and stored here under
   the SHA-256 hash of the text. Texts with a similar meaning get vectors
   that point in a similar direction, so the closest notes to a question
   are found with VECTOR_DISTANCE('cosine', ...).
   The text itself is not stored here, only its hash and its vector.
   ===================================================================== */

USE Legatus;
GO

IF CAST(SERVERPROPERTY('ProductMajorVersion') AS INT) < 17
BEGIN
    PRINT 'SQL Server 2025 or newer is needed for vector memory. Skipped: Legatus will use keyword recall.';
END
ELSE
BEGIN
    -- The VECTOR type needs database compatibility level 170.
    IF (SELECT compatibility_level FROM sys.databases WHERE name = 'Legatus') < 170
        EXEC (N'ALTER DATABASE Legatus SET COMPATIBILITY_LEVEL = 170;');

    IF OBJECT_ID('dbo.MemoryEmbeddings') IS NULL
        EXEC (N'
        CREATE TABLE dbo.MemoryEmbeddings
        (
            Model      NVARCHAR(100) NOT NULL,
            TextHash   BINARY(32)    NOT NULL,
            Embedding  VECTOR(768)   NOT NULL,
            CreatedAt  DATETIME2(0)  NOT NULL CONSTRAINT DF_MemoryEmbeddings_CreatedAt DEFAULT (SYSUTCDATETIME()),
            CONSTRAINT PK_MemoryEmbeddings PRIMARY KEY (Model, TextHash)
        );');

    PRINT 'Vector memory is ready.';
END
GO
