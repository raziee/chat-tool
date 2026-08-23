using ChatTool.Core.Entities;
using ChatTool.Core.Services;
using ChatTool.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace ChatTool.Infrastructure.Services;

public sealed class ChatService(
    AppDbContext db,
    IConfiguration configuration) : IChatService
{
    private readonly string _uploadPath = configuration["Uploads:Path"] ?? Path.Combine(Directory.GetCurrentDirectory(), "uploads");

    public async Task<ChatSession?> GetSessionAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken = default) =>
        await db.ChatSessions.FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<ChatSession>> GetSessionsAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await db.ChatSessions
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.UpdatedAt)
            .ToListAsync(cancellationToken);

    public async Task<ChatSession> CreateSessionAsync(
        Guid userId, string? title, string? systemPrompt, string provider, string model,
        CancellationToken cancellationToken = default)
    {
        var session = new ChatSession
        {
            UserId = userId,
            Title = title ?? "گفتگوی جدید",
            SystemPrompt = systemPrompt,
            Provider = provider,
            Model = model
        };

        db.ChatSessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);
        return session;
    }

    public async Task<bool> DeleteSessionAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken = default)
    {
        var session = await GetSessionAsync(userId, sessionId, cancellationToken);
        if (session is null) return false;
        db.ChatSessions.Remove(session);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<ChatSession?> UpdateSessionAsync(
        Guid userId, Guid sessionId, string? title, string? systemPrompt,
        CancellationToken cancellationToken = default)
    {
        var session = await GetSessionAsync(userId, sessionId, cancellationToken);
        if (session is null) return null;

        if (title is not null) session.Title = title;
        if (systemPrompt is not null) session.SystemPrompt = systemPrompt;
        session.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return session;
    }

    public async Task<IReadOnlyList<Message>> GetMessagesAsync(
        Guid userId, Guid sessionId, CancellationToken cancellationToken = default)
    {
        var session = await GetSessionAsync(userId, sessionId, cancellationToken);
        if (session is null) return [];

        return await db.Messages
            .Include(m => m.Attachments)
            .Where(m => m.SessionId == sessionId)
            .OrderBy(m => m.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<Message> AddUserMessageAsync(
        Guid userId, Guid sessionId, string content, CancellationToken cancellationToken = default)
    {
        var session = await GetSessionAsync(userId, sessionId, cancellationToken)
            ?? throw new InvalidOperationException("جلسه یافت نشد.");

        var message = new Message
        {
            SessionId = sessionId,
            Role = MessageRole.User,
            Content = content
        };

        db.Messages.Add(message);
        session.UpdatedAt = DateTime.UtcNow;

        if (session.Title == "گفتگوی جدید" && content.Length > 0)
            session.Title = content.Length > 40 ? content[..40] + "..." : content;

        await db.SaveChangesAsync(cancellationToken);
        return message;
    }

    public async Task<Message> SaveAssistantMessageAsync(
        Guid sessionId, string content, CancellationToken cancellationToken = default)
    {
        var message = new Message
        {
            SessionId = sessionId,
            Role = MessageRole.Assistant,
            Content = content
        };

        db.Messages.Add(message);
        var session = await db.ChatSessions.FindAsync([sessionId], cancellationToken);
        if (session is not null) session.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return message;
    }

    public async Task<Attachment> AddAttachmentAsync(
        Guid userId, Guid sessionId, string fileName, string contentType, Stream fileStream,
        CancellationToken cancellationToken = default)
    {
        var session = await GetSessionAsync(userId, sessionId, cancellationToken)
            ?? throw new InvalidOperationException("جلسه یافت نشد.");

        Directory.CreateDirectory(_uploadPath);
        var storedName = $"{Guid.NewGuid()}_{fileName}";
        var fullPath = Path.Combine(_uploadPath, storedName);

        await using var fs = File.Create(fullPath);
        await fileStream.CopyToAsync(fs, cancellationToken);

        var message = new Message
        {
            SessionId = sessionId,
            Role = MessageRole.User,
            Content = $"[فایل پیوست: {fileName}]"
        };

        var attachment = new Attachment
        {
            MessageId = message.Id,
            FileName = fileName,
            ContentType = contentType,
            StoragePath = storedName,
            SizeBytes = new FileInfo(fullPath).Length
        };

        message.Attachments.Add(attachment);
        db.Messages.Add(message);
        session.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return attachment;
    }
}
