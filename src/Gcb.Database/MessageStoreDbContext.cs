using Gcb.Database.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gcb.Database;

/// <summary> EF Core context for the message store: the update queue, chat lock/deferral state, recorded history, and per-chat context. </summary>
public sealed class MessageStoreDbContext(DbContextOptions<MessageStoreDbContext> options) : DbContext(options)
{
    /// <summary> Persisted update rows awaiting processing. </summary>
    public DbSet<ChatUpdateRow> ChatUpdates => Set<ChatUpdateRow>();

    /// <summary> Per-chat lock and deferral state; a row exists once a chat has been seen. </summary>
    public DbSet<ChatRegistryRow> ChatRegistry => Set<ChatRegistryRow>();

    /// <summary> Recorded processing turns, kept per chat and ordered by time. </summary>
    public DbSet<ChatHistoryRow> ChatHistory => Set<ChatHistoryRow>();

    /// <summary> Per-chat ongoing context; one row per chat, overwritten each turn. </summary>
    public DbSet<ChatContextRow> ChatContext => Set<ChatContextRow>();

    /// <summary> Queued bot replies awaiting delivery; a row is removed once its reply is sent or dropped. </summary>
    public DbSet<OutboxMessageRow> OutboxMessages => Set<OutboxMessageRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ChatUpdateRow>(entity =>
        {
            entity.ToTable("chat_updates");
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Id).HasColumnName("id").ValueGeneratedOnAdd();
            entity.Property(row => row.ChatId).HasColumnName("chat_id");
            entity.Property(row => row.Timestamp).HasColumnName("timestamp");

            // Owned-entity JSON mapping stores the application update shape in a single jsonb column.
            entity.OwnsOne(row => row.Payload, payload => payload.ToJson("payload"));

            // Claims select the oldest pending update among unclaimed chats.
            entity.HasIndex(row => new { row.ChatId, row.Timestamp });
        });

        modelBuilder.Entity<ChatRegistryRow>(entity =>
        {
            entity.ToTable("chat_registry");
            entity.HasKey(row => row.ChatId);
            entity.Property(row => row.ChatId).HasColumnName("chat_id").ValueGeneratedNever();
            entity.Property(row => row.LockedAt).HasColumnName("locked_at");
            entity.Property(row => row.DelayedUntil).HasColumnName("delayed_until");
        });

        modelBuilder.Entity<ChatHistoryRow>(entity =>
        {
            entity.ToTable("chat_history");
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Id).HasColumnName("id").ValueGeneratedOnAdd();
            entity.Property(row => row.ChatId).HasColumnName("chat_id");
            entity.Property(row => row.Timestamp).HasColumnName("timestamp");

            // The turn's messages are stored together in a single jsonb column.
            entity.OwnsMany(row => row.Messages, messages => messages.ToJson("messages"));

            // History is read back as a chat's recent turns, ordered by time.
            entity.HasIndex(row => new { row.ChatId, row.Timestamp });
        });

        modelBuilder.Entity<ChatContextRow>(entity =>
        {
            entity.ToTable("chat_context");
            entity.HasKey(row => row.ChatId);
            entity.Property(row => row.ChatId).HasColumnName("chat_id").ValueGeneratedNever();
            entity.Property(row => row.UpdatedAt).HasColumnName("updated_at");
            entity.Property(row => row.Content).HasColumnName("content");
        });

        modelBuilder.Entity<OutboxMessageRow>(entity =>
        {
            entity.ToTable("outbox_message");
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Id).HasColumnName("id").ValueGeneratedOnAdd();
            entity.Property(row => row.ChatId).HasColumnName("chat_id");
            entity.Property(row => row.Text).HasColumnName("text");
            entity.Property(row => row.CreatedAt).HasColumnName("created_at");
        });
    }
}
