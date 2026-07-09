namespace Gcb.Database.Entities;

/// <summary> A queued reply row in the <c>outbox_message</c> table, awaiting delivery to its chat. </summary>
public sealed class OutboxMessageRow
{
    /// <summary> Store-generated row id; the send order (oldest id first). </summary>
    public long Id { get; init; }

    /// <summary> The chat the reply is sent to. </summary>
    public required long ChatId { get; init; }

    /// <summary> The reply text to send. </summary>
    public required string Text { get; init; }

    /// <summary> When the reply was enqueued. </summary>
    public required DateTimeOffset CreatedAt { get; init; }
}
