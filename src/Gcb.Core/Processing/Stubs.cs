using System.Diagnostics.CodeAnalysis;
using Gcb.Core.Updates;

namespace Gcb.Core.Processing;

// Placeholder seam the processing stage uses for a collaborator that does not exist yet: the chat-history read has
// no behaviour until chat-history recall exists. It depends only on the ongoing context, so the reader stays a no-op.

/// <summary> Reads recent chat history to give the agent context. Placeholder: returns nothing until chat-history exists. </summary>
public interface IChatHistoryReader
{
    /// <summary> Returns recent history for a chat within the given window; empty in this change. </summary>
    Task<IReadOnlyList<ChatUpdate>> ReadRecentAsync(long chatId, TimeSpan window, CancellationToken cancellationToken);
}

/// <summary> No-op chat-history reader placeholder. </summary>
[ExcludeFromCodeCoverage]
public sealed class NullChatHistoryReader : IChatHistoryReader
{
    public Task<IReadOnlyList<ChatUpdate>> ReadRecentAsync(long chatId, TimeSpan window, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ChatUpdate>>([]);
}
