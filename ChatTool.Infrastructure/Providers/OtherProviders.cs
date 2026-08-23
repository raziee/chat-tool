using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ChatTool.Core.Models;
using ChatTool.Core.Services;
using ChatTool.Infrastructure;

namespace ChatTool.Infrastructure.Providers;

public sealed class AnthropicProvider(IHttpClientFactory httpClientFactory) : IAiProvider
{
    public string ProviderName => "anthropic";
    public bool RequiresApiKey => true;
    public bool IsLocal => false;
    public string? DefaultBaseUrl => "https://api.anthropic.com";

    public async IAsyncEnumerable<string> StreamChatAsync(
        ChatRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(request.ApiKey))
            throw new InvalidOperationException("کلید API آنتروپیک تنظیم نشده است.");

        var client = httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Add("x-api-key", request.ApiKey);
        client.DefaultRequestHeaders.Add("anthropic-version", "2023-06-01");

        var systemMsg = request.Messages.FirstOrDefault(m => m.Role == ChatMessageRole.System)?.Content;
        var messages = request.Messages
            .Where(m => m.Role != ChatMessageRole.System)
            .Select(m => new { role = m.Role == ChatMessageRole.User ? "user" : "assistant", content = m.Content });

        var body = new Dictionary<string, object>
        {
            ["model"] = request.Model,
            ["max_tokens"] = 4096,
            ["stream"] = true,
            ["messages"] = messages.ToArray()
        };
        if (systemMsg is not null) body["system"] = systemMsg;

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "https://api.anthropic.com/v1/messages")
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };

        using var response = await client.SendAsync(httpRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var reader = new StreamReader(stream);

        while (!reader.EndOfStream && !cancellationToken.IsCancellationRequested)
        {
            var line = await reader.ReadLineAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(line) || !line.StartsWith("data: ", StringComparison.Ordinal)) continue;

            var data = line["data: ".Length..];
            var chunk = JsonSerializer.Deserialize<AnthropicStreamChunk>(data, JsonDefaults.Options);
            if (chunk?.Type == "content_block_delta" && chunk.Delta?.Text is not null)
                yield return chunk.Delta.Text;
        }
    }

    public Task<IReadOnlyList<string>> GetAvailableModelsAsync(
        string? apiKey, string? baseUrl, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<string>>([
            "claude-sonnet-4-20250514",
            "claude-3-5-sonnet-20241022",
            "claude-3-5-haiku-20241022",
            "claude-3-opus-20240229"
        ]);

    private sealed record AnthropicStreamChunk(
        [property: JsonPropertyName("type")] string? Type,
        AnthropicDelta? Delta);
    private sealed record AnthropicDelta(string? Text);
}

public sealed class OllamaProvider(IHttpClientFactory httpClientFactory) : IAiProvider
{
    public string ProviderName => "ollama";
    public bool RequiresApiKey => false;
    public bool IsLocal => true;
    public string? DefaultBaseUrl => "http://localhost:11434";

    public async IAsyncEnumerable<string> StreamChatAsync(
        ChatRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var baseUrl = (request.BaseUrl ?? DefaultBaseUrl)?.TrimEnd('/') ?? DefaultBaseUrl!;
        var client = httpClientFactory.CreateClient();

        var body = new
        {
            model = request.Model,
            stream = true,
            messages = request.Messages.Select(m => new
            {
                role = m.Role.ToString().ToLowerInvariant(),
                content = m.Content
            })
        };

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/api/chat")
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };

        using var response = await client.SendAsync(httpRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var reader = new StreamReader(stream);

        while (!reader.EndOfStream && !cancellationToken.IsCancellationRequested)
        {
            var line = await reader.ReadLineAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(line)) continue;

            var chunk = JsonSerializer.Deserialize<OllamaStreamChunk>(line, JsonDefaults.Options);
            if (chunk?.Message?.Content is not null)
                yield return chunk.Message.Content;
        }
    }

    public async Task<IReadOnlyList<string>> GetAvailableModelsAsync(
        string? apiKey, string? baseUrl, CancellationToken cancellationToken = default)
    {
        var url = (baseUrl ?? DefaultBaseUrl)?.TrimEnd('/') ?? DefaultBaseUrl!;
        var client = httpClientFactory.CreateClient();
        try
        {
            var response = await client.GetFromJsonAsync<OllamaTagsResponse>(
                $"{url}/api/tags", JsonDefaults.Options, cancellationToken);
            return response?.Models?.Select(m => m.Name).Where(n => !string.IsNullOrEmpty(n)).ToList() ?? [];
        }
        catch
        {
            return [];
        }
    }

    private sealed record OllamaStreamChunk(OllamaMessage? Message);
    private sealed record OllamaMessage(string? Content);
    private sealed record OllamaTagsResponse(OllamaModel[]? Models);
    private sealed record OllamaModel(string Name);
}
