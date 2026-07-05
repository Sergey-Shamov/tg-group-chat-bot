namespace Gcb.Core.Updates;

/// <summary> Kind of a received update, distinguishing text messages from other update types. </summary>
public enum ChatUpdateKind
{
    /// <summary> An update carrying no text message; only metadata is recorded. </summary>
    Other = 0,

    /// <summary> A text message. </summary>
    TextMessage = 1,
}

/// <summary>
///     A polled Telegram update in the application's own stable shape, persisted as the update payload.
///     Mapped from a Telegram update; independent of the Telegram client's types so its evolution stays under our control.
/// </summary>
public sealed class ChatUpdate
{
    /// <summary> Telegram's update id (one past the highest handled id advances the poll offset). Distinct from the store row id. </summary>
    public required int UpdateId { get; init; }

    /// <summary> Id of the chat the update belongs to; the key updates are grouped and claimed by. </summary>
    public required long ChatId { get; init; }

    /// <summary> Kind of update, distinguishing a text message from other update types. </summary>
    public required ChatUpdateKind Kind { get; init; }

    /// <summary> Id of the sender, when the update has one. </summary>
    public long? SenderId { get; init; }

    /// <summary> Sender's username, when present. </summary>
    public string? SenderUsername { get; init; }

    /// <summary> The message text, when the update carries a text message; otherwise null. </summary>
    public string? Text { get; init; }

    /// <summary> When the message was sent, as reported by Telegram. </summary>
    public DateTimeOffset? MessageTimestamp { get; init; }
}
