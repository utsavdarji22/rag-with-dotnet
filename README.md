# RAGDemo

This solution contains two .NET console applications:

- **DataLoad** extracts text from a PDF, splits it into overlapping chunks, creates embeddings, and inserts the text and vectors into `dbo.DocumentChunks`.
- **Chat** embeds each question, retrieves the five nearest document chunks, and sends the question, retrieved context, and recent conversation to a chat model to generate a grounded answer with chunk citations.

Both projects use EF Core 10 and SQL Server's native `VECTOR` type and `VECTOR_DISTANCE` function. Embeddings and chat completions use Fireworks. Use SQL Server 2025 (17.x) or a compatible Azure SQL service.

## Configure the vector dimension

The sample requests 1536 dimensions from the embedding provider. Keep `DocumentChunksDbContext.VectorDimensions`, the embeddings request, and the SQL column definition in sync if you change it:

- `Shared\DocumentChunksDbContext.cs`
- `sql\CreateDocumentChunks.sql` (only needed if creating the table manually)

`DataLoad` uses EF Core `EnsureCreated` to create the table when the database has no tables. If the table already exists, its vector dimension must match. Run `DataLoad` before `Chat`.

## Configure credentials

Set these environment variables in the shell where you run the applications:

- `FIREWORKS_API_KEY` - your Fireworks API token.
- `OPENAI_EMBEDDING_MODEL` - the embedding model to use.
- `FIREWORKS_CHAT_MODEL` - the chat completion model to use.
- `SQLSERVER_CONNECTION_STRING` - a Microsoft.Data.SqlClient connection string for the target database.

Example in PowerShell:

```powershell
$env:FIREWORKS_API_KEY = "your-api-key"
$env:OPENAI_EMBEDDING_MODEL = "your-embedding-model"
$env:FIREWORKS_CHAT_MODEL = "your-chat-model"
$env:SQLSERVER_CONNECTION_STRING = "Server=localhost;Database=VectorSample;Integrated Security=true;TrustServerCertificate=true"
```

The Chat launch profile sets example model names and the SQL connection string. Keep API keys in a local environment variable rather than committing them to launch settings.

## Run

From the solution directory:

```powershell
dotnet run --project DataLoad
dotnet run --project Chat
```

Set `PDF_FILE_PATH` in `DataLoad\Properties\launchSettings.json` to your PDF path. If it is empty, the app prompts for a path.

```powershell
dotnet run --project DataLoad
```

The loader extracts selectable PDF text. Scanned/image-only PDFs require OCR before loading. Chunks are about 1000 characters with a 100-character overlap. Each run appends its chunks; it does not deduplicate documents already loaded.

In Chat, ask multiple questions in one session and enter `/exit` to quit. The assistant uses the retrieved chunks as context, says when they do not contain enough information, and cites chunk IDs in its answers.
