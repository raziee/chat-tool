namespace ChatTool.Core.Models;

public enum ChatMessageRole
{
    System,
    User,
    Assistant
}

public sealed record ChatMessageDto(ChatMessageRole Role, string Content);

public sealed record ChatRequest(
    string Provider,
    string Model,
    IReadOnlyList<ChatMessageDto> Messages,
    string? ApiKey,
    string? BaseUrl);

public sealed record ProviderInfo(
    string Id,
    string Name,
    bool RequiresApiKey,
    bool IsLocal,
    string? DefaultBaseUrl);
