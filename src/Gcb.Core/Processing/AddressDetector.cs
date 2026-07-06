using System.Text.RegularExpressions;
using Gcb.Core.Updates;

namespace Gcb.Core.Processing;

/// <summary> Decides whether a chat's pending updates address the bot, by finding a reference to the bot's username in their text. </summary>
public static partial class AddressDetector
{
    /// <summary> Matches an '@username' mention on token boundaries, so '@bot' matches but '@bot2' or 'email@bot' does not. </summary>
    [GeneratedRegex(@"(?<![A-Za-z0-9_@])@(?<name>[A-Za-z0-9_]+)", RegexOptions.IgnoreCase)]
    private static partial Regex MentionRegex();

    /// <summary>
    ///     Returns true when any update's text mentions the bot by username. Usernames are compared case-insensitively,
    ///     as Telegram treats them. When the bot's username is unknown, nothing addresses it.
    /// </summary>
    public static bool AddressesBot(IEnumerable<ChatUpdate> updates, string? botUsername)
    {
        if (string.IsNullOrEmpty(botUsername))
        {
            return false;
        }

        foreach (var update in updates)
        {
            if (update.Text is not { } text)
            {
                continue;
            }

            foreach (Match match in MentionRegex().Matches(text))
            {
                if (string.Equals(match.Groups["name"].Value, botUsername, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
