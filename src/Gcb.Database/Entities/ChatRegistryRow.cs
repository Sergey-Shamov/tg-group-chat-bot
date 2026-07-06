namespace Gcb.Database.Entities;

/// <summary>
///     A chat's row in the <c>chat_registry</c> table, carrying its lock and deferral state. A row exists once
///     a chat has been seen; its columns say whether the chat is currently claimed and until when it is deferred.
/// </summary>
public sealed class ChatRegistryRow
{
    /// <summary> Id of the chat; primary key, giving one registry row per chat. </summary>
    public required long ChatId { get; init; }

    /// <summary> When the current claim was taken, or null when the chat is not claimed. A claim older than the lease is treated as free. </summary>
    public DateTimeOffset? LockedAt { get; set; }

    /// <summary> The instant before which the chat must not be claimed, or null when it is not deferred. </summary>
    public DateTimeOffset? DelayedUntil { get; set; }
}
