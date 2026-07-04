using System.Diagnostics.CodeAnalysis;

namespace GroupChatBot.Configuration;

/// <summary> Configuration for connecting to and receiving updates from the Telegram Bot API. </summary>
[ExcludeFromCodeCoverage]
public sealed class TelegramOptions
{
    /// <summary> Configuration section name these options bind to. </summary>
    public const string SectionName = "Telegram";

    /// <summary> Bot token used to authenticate with the Telegram Bot API. </summary>
    public string BotToken { get; init; } = string.Empty;

    /// <summary> Long-poll timeout in seconds passed to getUpdates. Telegram holds the connection open up to this long when no updates are available. </summary>
    public int LongPollTimeoutSeconds { get; init; } = 10;

    /// <summary> Filesystem path where the last confirmed update offset is persisted, so handled updates are not reprocessed across restarts. </summary>
    public string OffsetFilePath { get; init; } = "offset.txt";
}
