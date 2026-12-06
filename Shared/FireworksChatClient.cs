using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace SQLVectorColumnSample.Shared;

internal sealed class FireworksChatClient : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly string _model;

    public FireworksChatClient()
    {
        string apiKey = GetRequiredEnvironmentVariable("FIREWORKS_API_KEY");
        _model = GetRequiredEnvironmentVariable("FIREWORKS_CHAT_MODEL");
        _httpClient = new HttpClient();
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
    }

    public async Task<string> GetAnswerAsync(
        IReadOnlyList<ChatMessage> messages,
        CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "https://api.fireworks.ai/inference/v1/chat/completions")
        {
            Content = new StringContent(
                JsonSerializer.Serialize(
                    new { model = _model, messages },
                    new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }),
                Encoding.UTF8,
                "application/json")
        };

        using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
        string responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Fireworks chat request failed with {(int)response.StatusCode} ({response.StatusCode}): {responseBody}");
        }

        using JsonDocument document = JsonDocument.Parse(responseBody);
        string? answer = document.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString();

        return string.IsNullOrWhiteSpace(answer)
            ? throw new InvalidOperationException("The Fireworks chat response did not contain an answer.")
            : answer;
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

internal sealed record ChatMessage(string Role, string Content);
