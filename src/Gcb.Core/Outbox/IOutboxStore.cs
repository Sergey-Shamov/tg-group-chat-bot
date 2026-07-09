namespace Gcb.Core.Outbox;

/// <summary> A queued reply awaiting delivery: its store row id, target chat, and text. </summary>
public sealed class OutboxMessage
{
    /// <summary> Store-generated row id; also the send order (oldest id first). </summary>
    public required long Id { get; init; }

    /// <summary> The chat the reply is sent to. </summary>
    public required long ChatId { get; init; }

    /// <summary> The reply text to send. </summary>
    public required string Text { get; init; }
}

/// <summary> Stores the bot's queued replies durably: enqueue a reply, take the oldest, and delete one once sent. </summary>
public interface IOutboxStore
{
    /// <summary> Enqueues a reply for a chat as a durable record. </summary>
    Task EnqueueAsync(long chatId, string text, CancellationToken cancellationToken);

    /// <summary> Returns the oldest queued reply, or null when the outbox is empty. </summary>
    Task<OutboxMessage?> PeekOldestAsync(CancellationToken cancellationToken);

    /// <summary> Deletes a queued reply by its row id, after it has been sent or dropped. </summary>
    Task DeleteAsync(long id, CancellationToken cancellationToken);
}
