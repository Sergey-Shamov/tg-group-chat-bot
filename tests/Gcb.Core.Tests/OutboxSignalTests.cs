using Gcb.Core.Outbox;

namespace Gcb.Core.Tests;

/// <summary> The outbox wake signal: a raise wakes a waiter, raises coalesce, and a wait times out when unsignalled. </summary>
public sealed class OutboxSignalTests
{
    [Fact]
    public async Task Signal_wakes_a_waiter()
    {
        using var signal = new OutboxSignal();
        signal.Signal();

        var woken = await signal.WaitAsync(TimeSpan.FromSeconds(1), CancellationToken.None);

        Assert.True(woken);
    }

    [Fact]
    public async Task Raises_before_a_wait_coalesce_into_one()
    {
        using var signal = new OutboxSignal();
        signal.Signal();
        signal.Signal(); // Extra raise is coalesced, not queued.

        Assert.True(await signal.WaitAsync(TimeSpan.Zero, CancellationToken.None));
        // The second wait sees no pending signal.
        Assert.False(await signal.WaitAsync(TimeSpan.Zero, CancellationToken.None));
    }

    [Fact]
    public async Task Wait_times_out_when_not_signalled()
    {
        using var signal = new OutboxSignal();

        Assert.False(await signal.WaitAsync(TimeSpan.Zero, CancellationToken.None));
    }
}
