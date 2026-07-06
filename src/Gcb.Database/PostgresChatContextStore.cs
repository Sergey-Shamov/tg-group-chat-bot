using Gcb.Core.History;
using Microsoft.EntityFrameworkCore;

namespace Gcb.Database;

/// <summary> PostgreSQL-backed <see cref="IChatContextStore"/>: one <c>chat_context</c> row per chat, overwritten on write. </summary>
public sealed class PostgresChatContextStore(MessageStoreDbContext dbContext, TimeProvider timeProvider) : IChatContextStore
{
    public async Task<string?> ReadAsync(long chatId, CancellationToken cancellationToken) =>
        await dbContext.ChatContext
            .AsNoTracking()
            .Where(row => row.ChatId == chatId)
            .Select(row => row.Content)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task WriteAsync(long chatId, string content, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        // Upsert: replace the chat's context if it exists, otherwise insert it.
        await dbContext.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO chat_context (chat_id, updated_at, content)
             VALUES ({chatId}, {now}, {content})
             ON CONFLICT (chat_id) DO UPDATE SET updated_at = {now}, content = {content}
             """,
            cancellationToken);
    }
}
