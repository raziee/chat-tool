using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ChatTool.Core.Models;
using ChatTool.Core.Services;
using ChatTool.Infrastructure;

namespace ChatTool.Infrastructure.Providers;

public abstract class OpenAiCompatibleProvider(IHttpClientFactory httpClientFactory) : IAiProvider
{
    public abstract string ProviderName { get; }
    public abstract bool RequiresApiKey { get; }
    public abstract bool IsLocal { get; }
    public abstract string? DefaultBaseUrl { get; }

    protected abstract string DisplayName { get; }

    public async IAsyncEnumerable<string> StreamChatAsync(
        ChatRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var baseUrl = (request.BaseUrl ?? DefaultBaseUrl)?.TrimEnd('/') ?? throw new InvalidOperationException("آدرس پایه تنظیم نشده است.");
        var client = httpClientFactory.CreateClient();
        if (RequiresApiKey && !string.IsNullOrEmpty(request.ApiKey))
            client.DefaultRequestHeaders.Authorization = new("Bearer", request.ApiKey);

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

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/chat/completions")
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
            if (data == "[DONE]") break;

            var chunk = JsonSerializer.Deserialize<OpenAiStreamChunk>(data, JsonDefaults.Options);
            var content = chunk?.Choices?.FirstOrDefault()?.Delta?.Content;
            if (!string.IsNullOrEmpty(content))
                yield return content;
        }
    }

    public async Task<IReadOnlyList<string>> GetAvailableModelsAsync(
        string? apiKey, string? baseUrl, CancellationToken cancellationToken = default)
    {
        var url = (baseUrl ?? DefaultBaseUrl)?.TrimEnd('/') ?? throw new InvalidOperationException("آدرس پایه تنظیم نشده است.");
        var client = httpClientFactory.CreateClient();
        if (RequiresApiKey && !string.IsNullOrEmpty(apiKey))
            client.DefaultRequestHeaders.Authorization = new("Bearer", apiKey);

        try
        {
            var response = await client.GetFromJsonAsync<OpenAiModelsResponse>(
                $"{url}/models", JsonDefaults.Options, cancellationToken);
            return response?.Data?.Select(m => m.Id).Where(id => !string.IsNullOrEmpty(id)).ToList() ?? [];
        }
        catch
        {
            return [];
        }
    }

    private sealed record OpenAiStreamChunk(OpenAiChoice[]? Choices);
    private sealed record OpenAiChoice(OpenAiDelta? Delta);
    private sealed record OpenAiDelta(string? Content);
    private sealed record OpenAiModelsResponse(OpenAiModel[]? Data);
    private sealed record OpenAiModel(string Id);
}

public sealed class OpenAiProvider(IHttpClientFactory httpClientFactory) : OpenAiCompatibleProvider(httpClientFactory)
{
    public override string ProviderName => "openai";
    public override bool RequiresApiKey => true;
    public override bool IsLocal => false;
    public override string? DefaultBaseUrl => "https://api.openai.com/v1";
    protected override string DisplayName => "OpenAI";
}

public sealed class OpenRouterProvider(IHttpClientFactory httpClientFactory) : OpenAiCompatibleProvider(httpClientFactory)
{
    public override string ProviderName => "openrouter";
    public override bool RequiresApiKey => true;
    public override bool IsLocal => false;
    public override string? DefaultBaseUrl => "https://openrouter.ai/api/v1";
    protected override string DisplayName => "OpenRouter";
}

public sealed class LmStudioProvider(IHttpClientFactory httpClientFactory) : OpenAiCompatibleProvider(httpClientFactory)
{
    public override string ProviderName => "lmstudio";
    public override bool RequiresApiKey => false;
    public override bool IsLocal => true;
    public override string? DefaultBaseUrl => "http://localhost:1234/v1";
    protected override string DisplayName => "LM Studio";
}
