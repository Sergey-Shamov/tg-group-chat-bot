using Gcb.Core.History;

namespace Gcb.Core.Updates;

/// <summary>
///     Durable per-chat work queue for polled updates. Updates are appended; a worker claims the pending
///     updates of one chat exclusively, works on them, then completes the claim to remove them and release the chat.
/// </summary>
public interface IMessageStore
{
    /// <summary> Appends an update to the store under its chat id. </summary>
    Task AppendAsync(ChatUpdate update, CancellationToken cancellationToken);

    /// <summary>
    ///     Claims the pending updates of the chat with the oldest pending update among chats not currently claimed,
    ///     making that chat exclusive to the caller until the claim is completed. Returns null when nothing is available.
    /// </summary>
    Task<ClaimedBatch?> ClaimAsync(CancellationToken cancellationToken);

    /// <summary>
    ///     Completes a claim, in one transaction: records the turn's history (the batch's member messages, plus the
    ///     bot's reply when one was produced), removes exactly the claimed updates, and releases the chat — leaving
    ///     updates that arrived for that chat after the claim was taken. <paramref name="botReply"/> is null when the
    ///     bot did not reply.
    /// </summary>
    Task CompleteAsync(ClaimedBatch batch, ChatHistoryMessage? botReply, CancellationToken cancellationToken);

    /// <summary>
    ///     Defers a claimed chat until the given instant: releases the chat and leaves its pending updates in place,
    ///     and the chat is not claimed again before that instant unless an appended update clears the deferral.
    /// </summary>
    Task DeferAsync(long chatId, DateTimeOffset delayedUntil, CancellationToken cancellationToken);

    /// <summary>
    ///     Returns the earliest future deferral instant among chats with pending updates, or null when none is deferred.
    ///     Lets the loop sleep exactly until the next chat becomes claimable rather than polling.
    /// </summary>
    Task<DateTimeOffset?> NearestDeferralAsync(CancellationToken cancellationToken);
}
