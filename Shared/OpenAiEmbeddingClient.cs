using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace SQLVectorColumnSample.Shared;

internal sealed class OpenAiEmbeddingClient : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly string _model;

    public OpenAiEmbeddingClient()
    {
        string apiKey = GetRequiredEnvironmentVariable("FIREWORKS_API_KEY");
        _model = GetRequiredEnvironmentVariable("OPENAI_EMBEDDING_MODEL");
        _httpClient = new HttpClient();
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
    }

    public async Task<float[][]> CreateEmbeddingsAsync(
        IReadOnlyList<string> inputs,
        CancellationToken cancellationToken = default)
    {
        if (inputs.Count == 0)
        {
            throw new ArgumentException("At least one input is required.", nameof(inputs));
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.fireworks.ai/inference/v1/embeddings")
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new
                {
                    model = _model,
                    input = inputs,
                    dimensions = DocumentChunksDbContext.VectorDimensions
                }),
                Encoding.UTF8,
                "application/json")
        };
        using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
        string responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"OpenAI embeddings request failed with {(int)response.StatusCode} ({response.StatusCode}): {responseBody}");
        }

        using JsonDocument document = JsonDocument.Parse(responseBody);
        JsonElement data = document.RootElement.GetProperty("data");
        var embeddings = new float[inputs.Count][];

        foreach (JsonElement item in data.EnumerateArray())
        {
            int index = item.GetProperty("index").GetInt32();
            if (index < 0 || index >= embeddings.Length || embeddings[index] is not null)
            {
                throw new InvalidOperationException("The embeddings response contained an invalid or duplicate input index.");
            }

            embeddings[index] = item.GetProperty("embedding")
                .EnumerateArray()
                .Select(value => value.GetSingle())
                .ToArray();
        }

        if (embeddings.Any(embedding => embedding is null))
        {
            throw new InvalidOperationException("The embeddings response did not contain a result for every input.");
        }

        int dimensions = embeddings[0].Length;
        if (dimensions == 0 || embeddings.Any(embedding => embedding.Length != dimensions))
        {
            throw new InvalidOperationException("The embeddings response contained vectors with inconsistent dimensions.");
        }

        return embeddings;
    }

    public void Dispose() => _httpClient.Dispose();

    private static string GetRequiredEnvironmentVariable(string name)
    {
        string? value = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"Set the {name} environment variable before running this application.")
            : value;
    }
}
