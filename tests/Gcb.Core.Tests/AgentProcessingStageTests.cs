using Gcb.Core.Agent;
using Gcb.Core.Configuration;
using Gcb.Core.History;
using Gcb.Core.Processing;
using Gcb.Core.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Gcb.Core.Tests;

/// <summary> The stage applies the agent's outcome: enqueue and complete on a reply, or defer when not completed. </summary>
public sealed class AgentProcessingStageTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 7, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Reply_outcome_enqueues_text_and_completes_with_the_bot_reply()
    {
        var store = new FakeMessageStore();
        var botReply = new ChatHistoryMessage { Sender = MessageSender.Bot, Text = "hey" };
        var stage = Stage(store, out var sender, out _, new AgentOutcome
        {
            Decision = new AgentDecision { Reply = true, Text = "hey" },
            BotReply = botReply,
            Completed = true,
        });

        await stage.ProcessAsync(TestBatch.ForChat(42, Now), CancellationToken.None);

        Assert.Equal(1, sender.EnqueueCount);
        Assert.Equal("hey", sender.LastText);
        Assert.Equal([42], store.Completed);
        Assert.Same(botReply, store.LastBotReply);
        Assert.Empty(store.Deferred);
    }

    [Fact]
    public async Task Silent_outcome_completes_with_no_reply_and_sends_nothing()
    {
        var store = new FakeMessageStore();
        var stage = Stage(store, out var sender, out _, new AgentOutcome
        {
            Decision = AgentDecision.Silent,
            Completed = true,
        });

        await stage.ProcessAsync(TestBatch.ForChat(7, Now), CancellationToken.None);

        Assert.Equal(0, sender.EnqueueCount);
        Assert.Equal([7], store.Completed);
        Assert.Null(store.LastBotReply);
        Assert.Empty(store.Deferred);
    }

    [Fact]
    public async Task Not_completed_outcome_defers_the_chat_and_completes_nothing()
    {
        var store = new FakeMessageStore();
        var stage = Stage(store, out var sender, out var clock, AgentOutcome.NotCompleted);

        await stage.ProcessAsync(TestBatch.ForChat(9, Now), CancellationToken.None);

        Assert.Equal(0, sender.EnqueueCount);
        Assert.Empty(store.Completed);
        var deferral = Assert.Single(store.Deferred);
        Assert.Equal(9, deferral.ChatId);
        Assert.Equal(clock.GetUtcNow() + new ProcessingOptions().DeferDelay, deferral.Until);
    }

    private static AgentProcessingStage Stage(
        FakeMessageStore store, out SpyBotResponseSender sender, out FakeTimeProvider clock, AgentOutcome outcome)
    {
        sender = new SpyBotResponseSender();
        clock = new FakeTimeProvider(Now);
        var agent = new SpyAgent { Outcome = outcome };
        var options = Options.Create(new ProcessingOptions());
        return new AgentProcessingStage(
            store,
            new SpyChatHistoryReader(),
            agent,
            sender,
            clock,
            options,
            NullLogger<AgentProcessingStage>.Instance);
    }
}
