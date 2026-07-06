using Gcb.Core.Configuration;
using Gcb.Core.Processing;
using Gcb.Core.Updates;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Gcb.Core.Tests;

/// <summary> The claim-inspect decision: addressed or capped processes now; a too-active or lone-message chat defers. </summary>
public sealed class ProcessingDecisionMakerTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch.AddHours(1);

    private readonly ProcessingOptions _options = new()
    {
        TooActiveAverageGap = TimeSpan.FromSeconds(2),
        DeferDelay = TimeSpan.FromSeconds(10),
        MaxWait = TimeSpan.FromSeconds(30),
        ActivityWindow = TimeSpan.FromSeconds(30),
    };

    [Fact]
    public void Addressed_processes_now_even_when_too_active()
    {
        // A fast burst that also mentions the bot: addressing wins.
        var batch = Batch(
            Msg(Now.AddSeconds(-3), "spam"),
            Msg(Now.AddSeconds(-2), "spam"),
            Msg(Now.AddSeconds(-1), "hey @group_bot"));

        Assert.Equal(ProcessingDecision.ProcessNow, Decide(batch, botUsername: "group_bot"));
    }

    [Fact]
    public void Cap_exceeded_processes_now_even_when_too_active()
    {
        // Oldest message is older than the max wait, though messages are still coming fast.
        var batch = Batch(
            Msg(Now.AddSeconds(-31), "old"),
            Msg(Now.AddSeconds(-1), "fast"),
            Msg(Now.AddSeconds(-0.5), "fast"));

        Assert.Equal(ProcessingDecision.ProcessNow, Decide(batch));
    }

    [Fact]
    public void Too_active_defers()
    {
        // Three messages within the last few seconds: average gap < 2s.
        var batch = Batch(
            Msg(Now.AddSeconds(-3), "a"),
            Msg(Now.AddSeconds(-2), "b"),
            Msg(Now.AddSeconds(-1), "c"));

        Assert.Equal(ProcessingDecision.Defer, Decide(batch));
    }

    [Fact]
    public void Calm_chat_processes_now()
    {
        // Recent messages spaced well beyond the minimum gap.
        var batch = Batch(
            Msg(Now.AddSeconds(-20), "a"),
            Msg(Now.AddSeconds(-8), "b"));

        Assert.Equal(ProcessingDecision.ProcessNow, Decide(batch));
    }

    [Fact]
    public void Lone_message_after_silence_defers()
    {
        // A single message that just arrived, not addressing the bot, within the cap.
        var batch = Batch(Msg(Now.AddSeconds(-1), "anyone there?"));

        Assert.Equal(ProcessingDecision.Defer, Decide(batch));
    }

    [Fact]
    public void Quiet_chat_with_messages_outside_the_window_processes_now()
    {
        // A burst that happened long ago (outside the activity window) and nothing since: the window is empty,
        // the chat has settled, and its oldest message is still within the cap.
        var options = new ProcessingOptions
        {
            TooActiveAverageGap = _options.TooActiveAverageGap,
            DeferDelay = _options.DeferDelay,
            MaxWait = TimeSpan.FromMinutes(5),
            ActivityWindow = _options.ActivityWindow,
        };
        var batch = Batch(
            Msg(Now.AddSeconds(-40), "a"),
            Msg(Now.AddSeconds(-39), "b"));

        Assert.Equal(ProcessingDecision.ProcessNow, Decide(batch, options: options));
    }

    private ProcessingDecision Decide(ClaimedBatch batch, string? botUsername = null, ProcessingOptions? options = null)
    {
        var identity = new BotIdentity { Username = botUsername };
        var time = new FakeTimeProvider(Now);
        var maker = new ProcessingDecisionMaker(identity, time, Options.Create(options ?? _options));
        return maker.Decide(batch);
    }

    private static ClaimedBatch Batch(params ChatUpdate[] updates) =>
        new()
        {
            ChatId = 1,
            ClaimedAt = Now,
            Updates = updates
                .Select((update, index) => new ClaimedUpdate { RowId = index + 1, Update = update })
                .ToList(),
        };

    private static ChatUpdate Msg(DateTimeOffset at, string text) =>
        new()
        {
            UpdateId = 1,
            ChatId = 1,
            Kind = ChatUpdateKind.TextMessage,
            Text = text,
            MessageTimestamp = at,
        };
}
