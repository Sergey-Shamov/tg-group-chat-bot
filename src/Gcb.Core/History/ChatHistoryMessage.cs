namespace Gcb.Core.History;

/// <summary> Who sent a message recorded in history. </summary>
public enum MessageSender
{
    /// <summary> A chat member (anyone other than the bot). </summary>
    Member = 0,

    /// <summary> The bot itself. </summary>
    Bot = 1,
}

/// <summary> A single message within a history entry, tagged with who sent it so the bot can recall its own contributions. </summary>
public sealed class ChatHistoryMessage
{
    /// <summary> Who sent this message: a member or the bot. </summary>
    public required MessageSender Sender { get; init; }

    /// <summary> Id of the sender, when known. </summary>
    public long? SenderId { get; init; }

    /// <summary> Username of the sender, when known. </summary>
    public string? SenderUsername { get; init; }

    /// <summary> The message text, when the message carried text. </summary>
    public string? Text { get; init; }

    /// <summary> When the message was sent. </summary>
    public DateTimeOffset? Timestamp { get; init; }
}
