using Gcb.Core.Agent;
using Gcb.Core.Configuration;
using Gcb.Core.Processing;
using Gcb.Core.Tests.Fakes;
using Gcb.Core.Updates;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Gcb.Core.Tests;

/// <summary> The processor claims one chat and processes or defers it, honours the lease deadline, and reports the idle timeout. </summary>
public sealed class ChatUpdatesProcessorTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch.AddHours(1);

    [Fact]
    public async Task TryProcessAsync_returns_false_when_nothing_is_claimable()
    {
        var store = new FakeMessageStore();

        Assert.False(await Processor(store).TryProcessAsync(CancellationToken.None));
    }

    [Fact]
    public async Task TryProcessAsync_processes_a_calm_chat()
    {
        var store = new FakeMessageStore();
        store.EnqueueClaim(TestBatch.ForChat(chatId: 1, Now.AddMinutes(-10))); // past the cap -> process

        Assert.True(await Processor(store).TryProcessAsync(CancellationToken.None));
        Assert.Equal([1], store.Completed);
        Assert.Empty(store.Deferred);
    }

    [Fact]
    public async Task TryProcessAsync_defers_a_too_active_chat()
    {
        var store = new FakeMessageStore();
        store.EnqueueClaim(FastBurst(chatId: 5));

        Assert.True(await Processor(store).TryProcessAsync(CancellationToken.None));
        Assert.Empty(store.Completed);
        var deferral = Assert.Single(store.Deferred);
        Assert.Equal(5, deferral.ChatId);
    }

    [Fact]
    public async Task TryProcessAsync_writes_nothing_when_the_deadline_elapses_mid_completion()
    {
        var store = new BlockingCompleteStore();
        store.EnqueueClaim(TestBatch.ForChat(chatId: 3, Now.AddMinutes(-10)));

        var options = new ProcessingOptions
        {
            LockTimeout = TimeSpan.FromMilliseconds(120),
            LockTimeoutMargin = TimeSpan.FromMilliseconds(20), // deadline = 100ms
        };

        Assert.True(await Processor(store, options).TryProcessAsync(CancellationToken.None));
        Assert.False(store.CompletedSuccessfully); // the write was cancelled, not applied
    }

    [Fact]
    public async Task GetTimeoutToNextDelayedChatAsync_returns_the_safety_timeout_when_no_deferral()
    {
        var store = new FakeMessageStore { NearestDeferral = null };
        var options = new ProcessingOptions { IdleSafetyTimeout = TimeSpan.FromSeconds(5) };

        Assert.Equal(TimeSpan.FromSeconds(5), await Processor(store, options).GetTimeoutToNextDelayedChatAsync(CancellationToken.None));
    }

    [Fact]
    public async Task GetTimeoutToNextDelayedChatAsync_returns_time_until_the_nearest_deferral_when_sooner()
    {
        var store = new FakeMessageStore { NearestDeferral = Now.AddSeconds(2) };
        var options = new ProcessingOptions { IdleSafetyTimeout = TimeSpan.FromSeconds(5) };

        Assert.Equal(TimeSpan.FromSeconds(2), await Processor(store, options).GetTimeoutToNextDelayedChatAsync(CancellationToken.None));
    }

    [Fact]
    public async Task GetTimeoutToNextDelayedChatAsync_returns_zero_when_the_deferral_has_passed()
    {
        var store = new FakeMessageStore { NearestDeferral = Now.AddSeconds(-1) };

        Assert.Equal(TimeSpan.Zero, await Processor(store).GetTimeoutToNextDelayedChatAsync(CancellationToken.None));
    }

    private static ChatUpdatesProcessor Processor(IMessageStore store, ProcessingOptions? options = null)
    {
        var opts = Options.Create(options ?? new ProcessingOptions());
        var time = new FixedTimeProvider(Now);
        var decisionMaker = new ProcessingDecisionMaker(new BotIdentity(), time, opts);
        var stage = new AgentProcessingStage(
            store, new NullChatHistoryReader(), new SpyAgent(), new NullBotResponseSender(), time, opts,
            NullLogger<AgentProcessingStage>.Instance);
        return new ChatUpdatesProcessor(store, decisionMaker, stage, time, opts, NullLogger<ChatUpdatesProcessor>.Instance);
    }

    private static ClaimedBatch FastBurst(long chatId) =>
        new()
        {
            ChatId = chatId,
            ClaimedAt = Now,
            Updates =
            [
                Update(chatId, 1, Now.AddSeconds(-3)),
                Update(chatId, 2, Now.AddSeconds(-2)),
                Update(chatId, 3, Now.AddSeconds(-1)),
            ],
        };

    private static ClaimedUpdate Update(long chatId, int updateId, DateTimeOffset at) =>
        new()
        {
            RowId = updateId,
            Update = new ChatUpdate
            {
                UpdateId = updateId,
                ChatId = chatId,
                Kind = ChatUpdateKind.TextMessage,
                Text = "x",
                MessageTimestamp = at,
            },
        };

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    /// <summary> A store whose CompleteAsync waits on the token, so a short deadline cancels it mid-write. </summary>
    private sealed class BlockingCompleteStore : IMessageStore
    {
        private readonly FakeMessageStore _inner = new();

        public bool CompletedSuccessfully { get; private set; }

        public void EnqueueClaim(ClaimedBatch batch) => _inner.EnqueueClaim(batch);

        public Task AppendAsync(ChatUpdate update, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<ClaimedBatch?> ClaimAsync(CancellationToken cancellationToken) => _inner.ClaimAsync(cancellationToken);

        public async Task CompleteAsync(ClaimedBatch batch, Gcb.Core.History.ChatHistoryMessage? botReply, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken); // blocks until the deadline cancels the token
            CompletedSuccessfully = true;
        }

        public Task DeferAsync(long chatId, DateTimeOffset delayedUntil, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task<DateTimeOffset?> NearestDeferralAsync(CancellationToken cancellationToken) =>
            Task.FromResult<DateTimeOffset?>(null);
    }
}
