using Gcb.Core.Outbox;
using Gcb.Core.Tests.Fakes;

namespace Gcb.Core.Tests;

/// <summary> The outbox-backed response sender enqueues the reply and wakes the worker. </summary>
public sealed class OutboxResponseSenderTests
{
    [Fact]
    public async Task EnqueueAsync_stores_the_reply_and_signals_the_worker()
    {
        var store = new FakeOutboxStore();
        using var signal = new OutboxSignal();
        var sender = new OutboxResponseSender(store, signal);

        await sender.EnqueueAsync(chatId: 42, "hello", CancellationToken.None);

        // The reply is queued...
        var queued = await store.PeekOldestAsync(CancellationToken.None);
        Assert.NotNull(queued);
        Assert.Equal(42, queued!.ChatId);
        Assert.Equal("hello", queued.Text);

        // ...and the worker was signalled (a waiter wakes immediately).
        Assert.True(await signal.WaitAsync(TimeSpan.Zero, CancellationToken.None));
    }
}
