using Gcb.Core.Agent;
using Gcb.Core.Configuration;
using Gcb.Core.Outbox;
using Gcb.Core.Processing;
using Gcb.Core.Tests.Fakes;
using Gcb.Core.Updates;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Gcb.Core.Tests;

/// <summary> The slim loop resolves a processor per iteration, drains claimable work, and idles until woken by a signal. </summary>
public sealed class ProcessingLoopTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch.AddHours(1);

    [Fact]
    public async Task Drains_multiple_ready_chats_back_to_back()
    {
        var store = new FakeMessageStore();
        for (long chatId = 1; chatId <= 3; chatId++)
        {
            store.EnqueueClaim(TestBatch.ForChat(chatId, Now.AddMinutes(-10)));
        }

        var signal = new ProcessingSignal();
        using var loop = BuildLoop(store, signal, out var cts);
        await loop.StartAsync(cts.Token);
        await WaitForAsync(() => store.Completed.Count == 3);
        await StopAsync(loop, cts);

        Assert.Equal([1, 2, 3], store.Completed);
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

    private static ProcessingLoop BuildLoop(IMessageStore store, ProcessingSignal signal, out CancellationTokenSource cts)
    {
        cts = new CancellationTokenSource();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(store);
        services.AddSingleton(signal);
        services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
        services.AddSingleton(Options.Create(new ProcessingOptions()));
        services.AddSingleton(new BotIdentity());
        services.AddScoped<IChatUpdatesProcessor, ChatUpdatesProcessor>();
        services.AddScoped<ProcessingDecisionMaker>();
        services.AddScoped<AgentProcessingStage>();
        services.AddSingleton<IChatHistoryReader, NullChatHistoryReader>();
        services.AddSingleton<IAgent, SpyAgent>();
        services.AddSingleton<IBotResponseSender, SpyBotResponseSender>();
        var provider = services.BuildServiceProvider();

        return new ProcessingLoop(
            provider.GetRequiredService<IServiceScopeFactory>(),
            signal,
            NullLogger<ProcessingLoop>.Instance);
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

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
