namespace Gcb.Database.Entities;

/// <summary> A chat's claim in the <c>chat_locks</c> table; a row exists exactly while its chat is claimed. </summary>
public sealed class ChatLockRow
{
    /// <summary> Id of the claimed chat; primary key, giving one claim per chat at a time. </summary>
    public required long ChatId { get; init; }

    /// <summary> When the claim was taken, so a reader can determine how long the chat has been claimed. </summary>
    public required DateTimeOffset LockedAt { get; init; }
}
