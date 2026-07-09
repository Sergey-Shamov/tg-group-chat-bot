using Gcb.Core.Outbox;
using Gcb.Database.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gcb.Database;

/// <summary> PostgreSQL-backed <see cref="IOutboxStore"/>: queued replies in the <c>outbox_message</c> table, oldest id first. </summary>
public sealed class PostgresOutboxStore(MessageStoreDbContext dbContext, TimeProvider timeProvider) : IOutboxStore
{
    public async Task EnqueueAsync(long chatId, string text, CancellationToken cancellationToken)
    {
        dbContext.OutboxMessages.Add(new OutboxMessageRow
        {
            ChatId = chatId,
            Text = text,
            CreatedAt = timeProvider.GetUtcNow(),
        });
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<OutboxMessage?> PeekOldestAsync(CancellationToken cancellationToken) =>
        await dbContext.OutboxMessages
            .AsNoTracking()
            .OrderBy(row => row.Id)
            .Select(row => new OutboxMessage { Id = row.Id, ChatId = row.ChatId, Text = row.Text })
            .FirstOrDefaultAsync(cancellationToken);

    public async Task DeleteAsync(long id, CancellationToken cancellationToken) =>
        await dbContext.OutboxMessages
            .Where(row => row.Id == id)
            .ExecuteDeleteAsync(cancellationToken);
}
