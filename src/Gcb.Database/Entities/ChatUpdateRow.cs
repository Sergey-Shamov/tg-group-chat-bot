using Gcb.Core.Updates;

namespace Gcb.Database.Entities;

/// <summary> A persisted update row in the <c>chat_updates</c> table. </summary>
public sealed class ChatUpdateRow
{
    /// <summary> Store-generated row id; the ordering key within the store, distinct from Telegram's update id. </summary>
    public long Id { get; init; }

    /// <summary> Id of the chat this update belongs to; updates are grouped and claimed by this key. </summary>
    public required long ChatId { get; init; }

    /// <summary> When the update arrived, used to order chats by their oldest pending update. </summary>
    public required DateTimeOffset Timestamp { get; init; }

    /// <summary> The update in the application's shape, stored as a JSON payload. </summary>
    public required ChatUpdate Payload { get; init; }
}
