namespace Gcb.Core.Outbox;

/// <summary> Sends the bot's reply at its own pace via the outbox. </summary>
public interface IBotResponseSender
{
    /// <summary> Enqueues a reply for a chat to be delivered by the outbox worker. </summary>
    Task EnqueueAsync(long chatId, string text, CancellationToken cancellationToken);
}

/// <summary>
///     The outbox-backed response sender: persists the reply to the outbox and wakes the worker so it is delivered
///     as soon as possible. Enqueuing is independent of the processing turn — the turn completes regardless of
///     whether this succeeds.
/// </summary>
public sealed class OutboxResponseSender(IOutboxStore store, OutboxSignal signal) : IBotResponseSender
{
    public async Task EnqueueAsync(long chatId, string text, CancellationToken cancellationToken)
    {
        await store.EnqueueAsync(chatId, text, cancellationToken);
        signal.Signal();
    }
}
