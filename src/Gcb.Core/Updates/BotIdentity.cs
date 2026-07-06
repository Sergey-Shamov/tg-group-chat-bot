namespace Gcb.Core.Updates;

/// <summary>
///     The bot's own identity, resolved from the Bot API at startup and read wherever the bot must recognise
///     itself — e.g. to tell when a message addresses it by username.
/// </summary>
public sealed class BotIdentity
{
    /// <summary> The bot's username without the leading '@', or null until resolved at startup. </summary>
    public string? Username { get; set; }
}
