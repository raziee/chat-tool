using ChatTool.Core.Entities;
using ChatTool.Core.Models;

namespace ChatTool.Core.Services;

public interface IAiProvider
{
    string ProviderName { get; }
    bool RequiresApiKey { get; }
    bool IsLocal { get; }
    string? DefaultBaseUrl { get; }

    IAsyncEnumerable<string> StreamChatAsync(ChatRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> GetAvailableModelsAsync(string? apiKey, string? baseUrl, CancellationToken cancellationToken = default);
}

public interface IAiProviderFactory
{
    IAiProvider GetActiveProvider();
    IAiProvider GetProvider(string providerName);
    ProviderInfo GetActiveProviderInfo();
}

public interface IAuthService
{
    Task<(bool Success, string? Token, string? Error)> RegisterAsync(string email, string password, CancellationToken cancellationToken = default);
    Task<(bool Success, string? Token, string? Error)> LoginAsync(string email, string password, CancellationToken cancellationToken = default);
    Guid? GetUserIdFromToken(string token);
}

public interface IChatService
{
    Task<ChatSession?> GetSessionAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ChatSession>> GetSessionsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<ChatSession> CreateSessionAsync(Guid userId, string? title, string? systemPrompt, string provider, string model, CancellationToken cancellationToken = default);
    Task<bool> DeleteSessionAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken = default);
    Task<ChatSession?> UpdateSessionAsync(Guid userId, Guid sessionId, string? title, string? systemPrompt, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Message>> GetMessagesAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken = default);
    Task<Message> AddUserMessageAsync(Guid userId, Guid sessionId, string content, CancellationToken cancellationToken = default);
    Task<Message> SaveAssistantMessageAsync(Guid sessionId, string content, CancellationToken cancellationToken = default);
    Task<Attachment> AddAttachmentAsync(Guid userId, Guid sessionId, string fileName, string contentType, Stream fileStream, CancellationToken cancellationToken = default);
}
