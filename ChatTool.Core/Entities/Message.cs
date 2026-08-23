namespace ChatTool.Core.Entities;

public enum MessageRole
{
    System = 0,
    User = 1,
    Assistant = 2
}

public sealed class Message
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SessionId { get; set; }
    public MessageRole Role { get; set; }
    public required string Content { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ChatSession Session { get; set; } = null!;
    public ICollection<Attachment> Attachments { get; set; } = [];
}
