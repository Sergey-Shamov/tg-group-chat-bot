using Gcb.Database.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gcb.Database;

/// <summary> EF Core context for the message store: the <c>chat_updates</c> queue and the <c>chat_registry</c> lock/deferral state. </summary>
public sealed class MessageStoreDbContext(DbContextOptions<MessageStoreDbContext> options) : DbContext(options)
{
    /// <summary> Persisted update rows awaiting processing. </summary>
    public DbSet<ChatUpdateRow> ChatUpdates => Set<ChatUpdateRow>();

    /// <summary> Per-chat lock and deferral state; a row exists once a chat has been seen. </summary>
    public DbSet<ChatRegistryRow> ChatRegistry => Set<ChatRegistryRow>();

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
    }
}
