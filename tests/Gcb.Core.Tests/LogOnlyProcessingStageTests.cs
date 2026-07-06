using Gcb.Core.Configuration;
using Gcb.Core.Processing;
using Gcb.Core.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Gcb.Core.Tests;

/// <summary> The log-only stage completes the claim and runs the placeholder seams without sending anything. </summary>
public sealed class LogOnlyProcessingStageTests
{
    [Fact]
    public async Task ProcessAsync_completes_the_claim()
    {
        var store = new FakeMessageStore();
        var stage = Stage(store, out _, out _, out var sender);
        var batch = TestBatch.ForChat(chatId: 42, claimedAt: DateTimeOffset.UnixEpoch);

        await stage.ProcessAsync(batch, CancellationToken.None);

        Assert.Equal([42], store.Completed);
        Assert.Null(store.LastBotReply);      // Log-only: no reply recorded to history.
        Assert.Equal(0, sender.EnqueueCount); // Nothing is sent in the log-only stage.
    }

    [Fact]
    public async Task ProcessAsync_runs_the_placeholder_seams_without_effect()
    {
        var store = new FakeMessageStore();
        var stage = Stage(store, out var history, out var agent, out var sender);
        var batch = TestBatch.ForChat(chatId: 7, claimedAt: DateTimeOffset.UnixEpoch);

        await stage.ProcessAsync(batch, CancellationToken.None);

        // The seams are wired (history read, agent considered) but produce no reply.
        Assert.Equal(1, history.ReadCount);
        Assert.Equal(1, agent.ConsiderCount);
        Assert.Equal(0, sender.EnqueueCount);
    }

    private static LogOnlyProcessingStage Stage(
        FakeMessageStore store,
        out SpyChatHistoryReader history,
        out SpyAgent agent,
        out SpyBotResponseSender sender)
    {
        history = new SpyChatHistoryReader();
        agent = new SpyAgent();
        sender = new SpyBotResponseSender();
        var options = Options.Create(new ProcessingOptions());
        return new LogOnlyProcessingStage(store, history, agent, options, NullLogger<LogOnlyProcessingStage>.Instance);
    }
}
