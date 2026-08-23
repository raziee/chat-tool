using ChatTool.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace ChatTool.Infrastructure.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<ChatSession> ChatSessions => Set<ChatSession>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<Attachment> Attachments => Set<Attachment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(entity =>
        {
            entity.HasIndex(u => u.Email).IsUnique();
            entity.Property(u => u.Email).HasMaxLength(256);
        });

        modelBuilder.Entity<ChatSession>(entity =>
        {
            entity.Property(s => s.Title).HasMaxLength(256);
            entity.Property(s => s.Provider).HasMaxLength(64);
            entity.Property(s => s.Model).HasMaxLength(128);
            entity.HasOne(s => s.User).WithMany(u => u.Sessions).HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Message>(entity =>
        {
            entity.Property(m => m.Content).HasMaxLength(100000);
            entity.HasOne(m => m.Session).WithMany(s => s.Messages).HasForeignKey(m => m.SessionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Attachment>(entity =>
        {
            entity.Property(a => a.FileName).HasMaxLength(256);
            entity.Property(a => a.ContentType).HasMaxLength(128);
            entity.Property(a => a.StoragePath).HasMaxLength(512);
            entity.HasOne(a => a.Message).WithMany(m => m.Attachments).HasForeignKey(a => a.MessageId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
