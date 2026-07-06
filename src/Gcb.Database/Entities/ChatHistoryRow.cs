using Gcb.Core.History;

namespace Gcb.Database.Entities;

/// <summary> A recorded processing turn in the <c>chat_history</c> table: its messages, kept for a chat and ordered by time. </summary>
public sealed class ChatHistoryRow
{
    /// <summary> Store-generated row id. </summary>
    public long Id { get; init; }

    /// <summary> Id of the chat this turn belongs to; history is grouped and ordered by this key and the timestamp. </summary>
    public required long ChatId { get; init; }

    /// <summary> When the turn was recorded (its completion time), used to order a chat's turns. </summary>
    public required DateTimeOffset Timestamp { get; init; }

    /// <summary> The turn's messages, stored together as a single JSON collection. </summary>
    public required IReadOnlyList<ChatHistoryMessage> Messages { get; init; }
}
