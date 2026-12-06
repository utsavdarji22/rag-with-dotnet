-- Keep this dimension in sync with DocumentChunksDbContext.VectorDimensions.
CREATE TABLE dbo.DocumentChunks
(
    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_DocumentChunks PRIMARY KEY,
    [Text] NVARCHAR(MAX) NOT NULL,
    [Vector] VECTOR(1536) NOT NULL
);
