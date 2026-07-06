using Gcb.Core.Configuration;
using Gcb.Core.History;
using Gcb.Core.Updates;
using Gcb.Database.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Gcb.Database;

/// <summary>
///     PostgreSQL-backed <see cref="IMessageStore"/>. Each chat has a <c>chat_registry</c> row carrying its lock and
///     deferral state. A claim atomically locks the oldest-waiting chat that is neither live-locked nor deferred;
///     completing or deferring releases the lock, and deferral leaves the pending updates in place.
/// </summary>
public sealed class PostgresMessageStore(
    MessageStoreDbContext dbContext,
    TimeProvider timeProvider,
    IOptions<ProcessingOptions> options) : IMessageStore
{
    /// <summary> How long a lock is honoured; a lock older than this is treated as free so a stranded chat recovers. </summary>
    private readonly TimeSpan _leaseDuration = options.Value.LockTimeout;

    public async Task AppendAsync(ChatUpdate update, CancellationToken cancellationToken)
    {
        dbContext.ChatUpdates.Add(new ChatUpdateRow
        {
            ChatId = update.ChatId,
            Timestamp = timeProvider.GetUtcNow(),
            Payload = update,
        });

        await dbContext.SaveChangesAsync(cancellationToken);

        // Ensure a registry row exists and clear any deferral, so fresh activity makes the chat claimable at once.
        await dbContext.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO chat_registry (chat_id, locked_at, delayed_until)
             VALUES ({update.ChatId}, NULL, NULL)
             ON CONFLICT (chat_id) DO UPDATE SET delayed_until = NULL
             """,
            cancellationToken);
    }

    public async Task<ClaimedBatch?> ClaimAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var leaseCutoff = now - _leaseDuration;

        // Atomically lock the oldest-waiting claimable chat: unlocked (or lease-expired), not deferred, and with pending
        // updates. FOR UPDATE SKIP LOCKED lets concurrent claimers pass over a row another is taking, so no chat is
        // claimed twice. Returns the locked chat id, or nothing when none is claimable.
        var claimedChatIds = await dbContext.Database
            .SqlQuery<long>(
                $"""
                 UPDATE chat_registry
                 SET locked_at = {now}
                 WHERE chat_id = (
                     SELECT r.chat_id
                     FROM chat_registry r
                     WHERE (r.locked_at IS NULL OR r.locked_at <= {leaseCutoff})
                       AND (r.delayed_until IS NULL OR r.delayed_until <= {now})
                       AND EXISTS (SELECT 1 FROM chat_updates u WHERE u.chat_id = r.chat_id)
                     ORDER BY (SELECT MIN(u.timestamp) FROM chat_updates u WHERE u.chat_id = r.chat_id)
                     LIMIT 1
                     FOR UPDATE SKIP LOCKED
                 )
                 RETURNING chat_id
                 """)
            .ToListAsync(cancellationToken);

        if (claimedChatIds.Count == 0)
        {
            return null;
        }

        var chatId = claimedChatIds[0];
        var updates = await dbContext.ChatUpdates
            .AsNoTracking()
            .Where(row => row.ChatId == chatId)
            .OrderBy(row => row.Id)
            .Select(row => new ClaimedUpdate { RowId = row.Id, Update = row.Payload })
            .ToListAsync(cancellationToken);

        return new ClaimedBatch
        {
            ChatId = chatId,
            ClaimedAt = now,
            Updates = updates,
        };
    }

    public async Task CompleteAsync(ClaimedBatch batch, ChatHistoryMessage? botReply, CancellationToken cancellationToken)
    {
        var rowIds = batch.Updates.Select(update => update.RowId).ToArray();

        // Record the turn, remove its updates, and release the chat as one unit: a turn cannot be discarded
        // without being recorded, and a crash between the steps leaves none of them applied.
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        dbContext.ChatHistory.Add(new ChatHistoryRow
        {
            ChatId = batch.ChatId,
            Timestamp = timeProvider.GetUtcNow(),
            Messages = BuildTurn(batch, botReply),
        });
        await dbContext.SaveChangesAsync(cancellationToken);

        await dbContext.ChatUpdates
            .Where(row => rowIds.Contains(row.Id))
            .ExecuteDeleteAsync(cancellationToken);

        await dbContext.ChatRegistry
            .Where(row => row.ChatId == batch.ChatId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.LockedAt, (DateTimeOffset?)null)
                    .SetProperty(row => row.DelayedUntil, (DateTimeOffset?)null),
                cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary> The turn's messages: the batch's updates as member messages, followed by the bot's reply when present. </summary>
    private static List<ChatHistoryMessage> BuildTurn(ClaimedBatch batch, ChatHistoryMessage? botReply)
    {
        var messages = batch.Updates
            .Select(claimed => claimed.Update)
            .Select(update => new ChatHistoryMessage
            {
                Sender = MessageSender.Member,
                SenderId = update.SenderId,
                SenderUsername = update.SenderUsername,
                Text = update.Text,
                Timestamp = update.MessageTimestamp,
            })
            .ToList();

        if (botReply is not null)
        {
            messages.Add(botReply);
        }

        return messages;
    }

    public async Task DeferAsync(long chatId, DateTimeOffset delayedUntil, CancellationToken cancellationToken)
    {
        // Release the lock and set the deferral; the chat's pending updates are left untouched.
        await dbContext.ChatRegistry
            .Where(row => row.ChatId == chatId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.LockedAt, (DateTimeOffset?)null)
                    .SetProperty(row => row.DelayedUntil, delayedUntil),
                cancellationToken);
    }

    public async Task<DateTimeOffset?> NearestDeferralAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        // Only deferrals still in the future matter, and only for chats that actually have pending updates to process.
        var nearest = await dbContext.ChatRegistry
            .Where(row => row.DelayedUntil != null
                && row.DelayedUntil > now
                && dbContext.ChatUpdates.Any(update => update.ChatId == row.ChatId))
            .MinAsync(row => (DateTimeOffset?)row.DelayedUntil, cancellationToken);

        return nearest;
    }
}
