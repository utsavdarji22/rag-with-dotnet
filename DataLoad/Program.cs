using Microsoft.Data.SqlTypes;
using UglyToad.PdfPig;
using SQLVectorColumnSample.Shared;

const int chunkSize = 1000;
const int chunkOverlap = 100;
const int embeddingBatchSize = 64;

string pdfPath = GetPdfPath();
List<string> chunks = ReadPdfChunks(pdfPath, chunkSize, chunkOverlap);
Console.WriteLine($"Extracted {chunks.Count} text chunks from {Path.GetFileName(pdfPath)}.");

using var embeddingClient = new OpenAiEmbeddingClient();
var embeddings = new List<float[]>(chunks.Count);

for (int offset = 0; offset < chunks.Count; offset += embeddingBatchSize)
{
    string[] batch = chunks.Skip(offset).Take(embeddingBatchSize).ToArray();
    float[][] batchEmbeddings = await embeddingClient.CreateEmbeddingsAsync(batch);
    if (batchEmbeddings.Any(embedding => embedding.Length != DocumentChunksDbContext.VectorDimensions))
    {
        throw new InvalidOperationException(
            $"The embedding model must return {DocumentChunksDbContext.VectorDimensions} dimensions to match the SQL vector column.");
    }

    embeddings.AddRange(batchEmbeddings);
    Console.WriteLine($"Created embeddings for {embeddings.Count} of {chunks.Count} chunks.");
}

string connectionString = GetRequiredEnvironmentVariable("SQLSERVER_CONNECTION_STRING");
await using var db = new DocumentChunksDbContext(
    DocumentChunksDbContext.CreateOptions(connectionString));
await db.Database.EnsureCreatedAsync();

db.DocumentChunks.AddRange(chunks.Select((text, index) => new DocumentChunk
{
    Text = text,
    Vector = new SqlVector<float>(embeddings[index])
}));
await db.SaveChangesAsync();

Console.WriteLine($"Loaded {chunks.Count} chunks into dbo.DocumentChunks.");

static string GetPdfPath()
{
    string? path = Environment.GetEnvironmentVariable("PDF_FILE_PATH");
    if (string.IsNullOrWhiteSpace(path))
    {
        Console.Write("Set PDF_FILE_PATH in launch settings or enter a PDF file path: ");
        path = Console.ReadLine();
    }

    if (string.IsNullOrWhiteSpace(path))
    {
        throw new ArgumentException("A PDF file path is required.");
    }

    path = path.Trim().Trim('"');
    string fullPath = Path.GetFullPath(path);
    if (!File.Exists(fullPath))
    {
        throw new FileNotFoundException("The PDF file was not found.", fullPath);
    }

    if (!string.Equals(Path.GetExtension(fullPath), ".pdf", StringComparison.OrdinalIgnoreCase))
    {
        throw new ArgumentException("The input file must have a .pdf extension.", nameof(path));
    }

    return fullPath;
}

static List<string> ReadPdfChunks(string pdfPath, int maxChunkLength, int overlap)
{
    var chunks = new List<string>();
    using PdfDocument document = PdfDocument.Open(pdfPath);

    foreach (var page in document.GetPages())
    {
        string pageText = page.Text;
        if (!string.IsNullOrWhiteSpace(pageText))
        {
            chunks.AddRange(ChunkText(pageText, maxChunkLength, overlap));
        }
    }

    if (chunks.Count == 0)
    {
        throw new InvalidOperationException(
            "No selectable text was found in the PDF. If it contains scanned pages, run OCR before loading it.");
    }

    return chunks;
}

static IEnumerable<string> ChunkText(string text, int maxChunkLength, int overlap)
{
    int start = 0;
    while (start < text.Length)
    {
        int end = Math.Min(start + maxChunkLength, text.Length);
        if (end < text.Length)
        {
            int boundary = text.LastIndexOfAny([' ', '\t', '\r', '\n'], end - 1, end - start);
            if (boundary > start + maxChunkLength / 2)
            {
                end = boundary;
            }
        }

        string chunk = text[start..end].Trim();
        if (chunk.Length > 0)
        {
            yield return chunk;
        }

        if (end == text.Length)
        {
            yield break;
        }

        start = Math.Max(start + 1, end - overlap);
        while (start < text.Length && !char.IsWhiteSpace(text[start]))
        {
            start++;
        }

        while (start < text.Length && char.IsWhiteSpace(text[start]))
        {
            start++;
        }
    }
}

static string GetRequiredEnvironmentVariable(string name)
{
    string? value = Environment.GetEnvironmentVariable(name);
    return string.IsNullOrWhiteSpace(value)
        ? throw new InvalidOperationException($"Set the {name} environment variable before running this application.")
        : value;
}
