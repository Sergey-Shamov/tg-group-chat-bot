namespace Gcb.Database.Entities;

/// <summary> A chat's ongoing context in the <c>chat_context</c> table: one row per chat, overwritten each turn. </summary>
public sealed class ChatContextRow
{
    /// <summary> Id of the chat; primary key, giving one context row per chat. </summary>
    public required long ChatId { get; init; }

    /// <summary> When the context was last written. </summary>
    public required DateTimeOffset UpdatedAt { get; set; }

    /// <summary> The bot's working memory for the chat, replaced each turn. </summary>
    public required string Content { get; set; }
}
