namespace Gcb.Core.History;

/// <summary> Stores one ongoing context per chat — the bot's working memory — which can be read and overwritten. </summary>
public interface IChatContextStore
{
    /// <summary> Returns the chat's current context, or null when it has never been written. </summary>
    Task<string?> ReadAsync(long chatId, CancellationToken cancellationToken);

    /// <summary> Overwrites the chat's context, replacing any previous value. </summary>
    Task WriteAsync(long chatId, string content, CancellationToken cancellationToken);
}
