using Gcb.Core.Updates;
using Gcb.Database.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Gcb.Database;

/// <summary>
///     PostgreSQL-backed <see cref="IMessageStore"/>. Per-chat exclusivity comes from the <c>chat_locks</c>
///     primary key: racing claimers insert the same chat id and all but one get a uniqueness violation.
/// </summary>
public sealed class PostgresMessageStore(MessageStoreDbContext dbContext, TimeProvider timeProvider) : IMessageStore
{
    /// <summary> PostgreSQL SQLSTATE for a unique-constraint violation (another worker claimed the chat first). </summary>
    private const string UniqueViolation = PostgresErrorCodes.UniqueViolation;

    public async Task AppendAsync(ChatUpdate update, CancellationToken cancellationToken)
    {
        dbContext.ChatUpdates.Add(new ChatUpdateRow
        {
            ChatId = update.ChatId,
            Timestamp = timeProvider.GetUtcNow(),
            Payload = update,
        });

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<ClaimedBatch?> ClaimAsync(CancellationToken cancellationToken)
    {
        // Try candidates from oldest-waiting to newest; a lost race on one chat moves on to the next.
        while (true)
        {
            var chatId = await OldestUnclaimedChatAsync(cancellationToken);
            if (chatId is null)
            {
                return null;
            }

            var lockedAt = timeProvider.GetUtcNow();
            if (!await TryLockAsync(chatId.Value, lockedAt, cancellationToken))
            {
                continue;
            }

            var updates = await dbContext.ChatUpdates
                .AsNoTracking()
                .Where(row => row.ChatId == chatId.Value)
                .OrderBy(row => row.Id)
                .Select(row => new ClaimedUpdate { RowId = row.Id, Update = row.Payload })
                .ToListAsync(cancellationToken);

            return new ClaimedBatch
            {
                ChatId = chatId.Value,
                ClaimedAt = lockedAt,
                Updates = updates,
            };
        }
    }

    public async Task CompleteAsync(ClaimedBatch batch, CancellationToken cancellationToken)
    {
        var rowIds = batch.Updates.Select(update => update.RowId).ToArray();

        await dbContext.ChatUpdates
            .Where(row => rowIds.Contains(row.Id))
            .ExecuteDeleteAsync(cancellationToken);

        await dbContext.ChatLocks
            .Where(row => row.ChatId == batch.ChatId)
            .ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary> Finds the chat with the oldest pending update among chats not currently claimed, or null. </summary>
    private async Task<long?> OldestUnclaimedChatAsync(CancellationToken cancellationToken)
    {
        var candidate = await dbContext.ChatUpdates
            .Where(row => !dbContext.ChatLocks.Any(alock => alock.ChatId == row.ChatId))
            .GroupBy(row => row.ChatId)
            .Select(group => new { ChatId = group.Key, Oldest = group.Min(row => row.Timestamp) })
            .OrderBy(group => group.Oldest)
            .Select(group => (long?)group.ChatId)
            .FirstOrDefaultAsync(cancellationToken);

        return candidate;
    }

    /// <summary> Inserts the chat's lock; returns false when another worker already holds it. </summary>
    private async Task<bool> TryLockAsync(long chatId, DateTimeOffset lockedAt, CancellationToken cancellationToken)
    {
        dbContext.ChatLocks.Add(new ChatLockRow { ChatId = chatId, LockedAt = lockedAt });
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: UniqueViolation })
        {
            // Another worker claimed this chat between selection and insert; detach and try the next candidate.
            dbContext.Entry(dbContext.ChatLocks.Local.First(row => row.ChatId == chatId)).State = EntityState.Detached;
            return false;
        }
    }
}
