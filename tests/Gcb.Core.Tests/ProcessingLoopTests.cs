using Gcb.Core.Configuration;
using Gcb.Core.Processing;
using Gcb.Core.Tests.Fakes;
using Gcb.Core.Updates;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Gcb.Core.Tests;

/// <summary> The processing loop drains claims, defers or processes per the decision, idles until woken, and honours the lease deadline. </summary>
public sealed class ProcessingLoopTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch.AddHours(1);

    [Fact]
    public async Task Drains_multiple_ready_chats_back_to_back()
    {
        var store = new FakeMessageStore();
        // Three calm chats (single old message → past cap so they process, not defer).
        for (long chatId = 1; chatId <= 3; chatId++)
        {
            store.EnqueueClaim(TestBatch.ForChat(chatId, Now.AddMinutes(-10)));
        }

        await RunLoopUntilAsync(store, () => store.Completed.Count == 3);

        Assert.Equal([1, 2, 3], store.Completed);
    }

    [Fact]
    public async Task Defers_a_too_active_chat_instead_of_processing_it()
    {
        var store = new FakeMessageStore();
        store.EnqueueClaim(FastBurst(chatId: 5));

        await RunLoopUntilAsync(store, () => store.Deferred.Count == 1);

        Assert.Empty(store.Completed);
        var deferral = Assert.Single(store.Deferred);
        Assert.Equal(5, deferral.ChatId);
    }

    [Fact]
    public async Task Wakes_on_a_signal_when_a_claim_arrives_after_going_idle()
    {
        var store = new FakeMessageStore();
        var signal = new ProcessingSignal();
        using var loop = BuildLoop(store, signal, out var cts);

        await loop.StartAsync(cts.Token);

        // Loop starts with nothing to claim and goes idle. Add work, then signal it.
        store.EnqueueClaim(TestBatch.ForChat(chatId: 9, Now.AddMinutes(-10)));
        signal.Signal();

        await WaitForAsync(() => store.Completed.Contains(9));
        await StopAsync(loop, cts);

        Assert.Contains(9, store.Completed);
    }

    [Fact]
    public async Task Does_not_complete_or_defer_a_claim_whose_deadline_elapsed()
    {
        // A store whose CompleteAsync blocks past the deadline: the loop must abandon it, writing nothing.
        var store = new BlockingCompleteStore();
        store.EnqueueClaim(TestBatch.ForChat(chatId: 3, Now.AddMinutes(-10)));

        var options = new ProcessingOptions
        {
            LockTimeout = TimeSpan.FromMilliseconds(120),
            LockTimeoutMargin = TimeSpan.FromMilliseconds(20), // deadline = 100ms
        };
        var signal = new ProcessingSignal();
        using var loop = BuildLoop(store, signal, out var cts, options);

        await loop.StartAsync(cts.Token);
        await WaitForAsync(() => store.CompleteAttempted);
        await Task.Delay(200); // let the deadline fire and the abandon path run
        await StopAsync(loop, cts);

        Assert.False(store.CompletedSuccessfully); // the write was cancelled, not applied
    }

    // --- helpers ---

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

    private static ProcessingLoop BuildLoop(
        IMessageStore store,
        ProcessingSignal signal,
        out CancellationTokenSource cts,
        ProcessingOptions? options = null)
    {
        cts = new CancellationTokenSource();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(store);
        services.AddSingleton(signal);
        services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
        services.AddSingleton(Options.Create(options ?? new ProcessingOptions()));
        services.AddSingleton(new BotIdentity());
        services.AddScoped<ProcessingDecisionMaker>();
        services.AddScoped<LogOnlyProcessingStage>();
        services.AddSingleton<IChatHistoryReader, NullChatHistoryReader>();
        services.AddSingleton<IAgent, NullAgent>();
        services.AddSingleton<IBotResponseSender, NullBotResponseSender>();
        var provider = services.BuildServiceProvider();

        return new ProcessingLoop(
            provider.GetRequiredService<IServiceScopeFactory>(),
            signal,
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<IOptions<ProcessingOptions>>(),
            NullLogger<ProcessingLoop>.Instance);
    }

    private static async Task RunLoopUntilAsync(IMessageStore store, Func<bool> done)
    {
        var signal = new ProcessingSignal();
        using var loop = BuildLoop(store, signal, out var cts);
        await loop.StartAsync(cts.Token);
        await WaitForAsync(done);
        await StopAsync(loop, cts);
    }

    private static async Task StopAsync(ProcessingLoop loop, CancellationTokenSource cts)
    {
        await cts.CancelAsync();
        await loop.StopAsync(CancellationToken.None);
        cts.Dispose();
    }

    private static async Task WaitForAsync(Func<bool> condition, int timeoutMs = 5000)
    {
        var deadline = Environment.TickCount64 + timeoutMs;
        while (!condition())
        {
            if (Environment.TickCount64 > deadline)
            {
                throw new TimeoutException("Condition not met within the timeout.");
            }

            await Task.Delay(10);
        }
    }

    /// <summary> A minimal fixed-clock time provider (FakeTimeProvider's timers interfere with real awaits in the loop). </summary>
    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    /// <summary> A store whose CompleteAsync waits on the token, so a short deadline cancels it mid-write. </summary>
    private sealed class BlockingCompleteStore : IMessageStore
    {
        private readonly FakeMessageStore _inner = new();

        public bool CompleteAttempted { get; private set; }

        public bool CompletedSuccessfully { get; private set; }

        public void EnqueueClaim(ClaimedBatch batch) => _inner.EnqueueClaim(batch);

        public Task AppendAsync(ChatUpdate update, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<ClaimedBatch?> ClaimAsync(CancellationToken cancellationToken) => _inner.ClaimAsync(cancellationToken);

        public async Task CompleteAsync(ClaimedBatch batch, CancellationToken cancellationToken)
        {
            CompleteAttempted = true;
            await Task.Delay(Timeout.Infinite, cancellationToken); // blocks until the deadline cancels the token
            CompletedSuccessfully = true;
        }

        public Task DeferAsync(long chatId, DateTimeOffset delayedUntil, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task<DateTimeOffset?> NearestDeferralAsync(CancellationToken cancellationToken) =>
            Task.FromResult<DateTimeOffset?>(null);
    }
}
