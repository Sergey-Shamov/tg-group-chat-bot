using Gcb.Core.Processing;
using Gcb.Core.Updates;

namespace Gcb.Core.Tests;

/// <summary> Detection of whether a chat's pending updates address the bot by username. </summary>
public sealed class AddressDetectorTests
{
    private const string BotUsername = "group_bot";

    [Fact]
    public void AddressesBot_true_when_a_message_mentions_the_username()
    {
        var updates = new[] { Text("hey @group_bot what do you think?") };

        Assert.True(AddressDetector.AddressesBot(updates, BotUsername));
    }

    [Fact]
    public void AddressesBot_is_case_insensitive()
    {
        var updates = new[] { Text("@Group_Bot hello") };

        Assert.True(AddressDetector.AddressesBot(updates, BotUsername));
    }

    [Fact]
    public void AddressesBot_finds_the_mention_in_any_pending_update()
    {
        var updates = new[] { Text("just chatting"), Text("oh, @group_bot come here") };

        Assert.True(AddressDetector.AddressesBot(updates, BotUsername));
    }

    [Fact]
    public void AddressesBot_false_when_no_message_mentions_the_username()
    {
        var updates = new[] { Text("nobody is talking to the bot"), Text("still not") };

        Assert.False(AddressDetector.AddressesBot(updates, BotUsername));
    }

    [Fact]
    public void AddressesBot_false_for_a_longer_username_sharing_the_prefix()
    {
        // '@group_bot2' must not count as a mention of 'group_bot'.
        var updates = new[] { Text("ping @group_bot2 not us") };

        Assert.False(AddressDetector.AddressesBot(updates, BotUsername));
    }

    [Fact]
    public void AddressesBot_false_when_the_at_sign_is_inside_a_token()
    {
        // An email-like token is not a mention.
        var updates = new[] { Text("mail me at bob@group_bot.example") };

        Assert.False(AddressDetector.AddressesBot(updates, BotUsername));
    }

    [Fact]
    public void AddressesBot_false_when_the_bot_username_is_unknown()
    {
        var updates = new[] { Text("@group_bot hi") };

        Assert.False(AddressDetector.AddressesBot(updates, botUsername: null));
    }

    [Fact]
    public void AddressesBot_ignores_updates_without_text()
    {
        var updates = new[]
        {
            new ChatUpdate { UpdateId = 1, ChatId = 1, Kind = ChatUpdateKind.Other },
        };

        Assert.False(AddressDetector.AddressesBot(updates, BotUsername));
    }

    private static ChatUpdate Text(string text) =>
        new() { UpdateId = 1, ChatId = 1, Kind = ChatUpdateKind.TextMessage, Text = text };
}
