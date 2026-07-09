using System.Diagnostics.Metrics;
using Gcb.Core.Observability;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Gcb.Core.Tests;

/// <summary> Verifies each <see cref="BotMetrics"/> method records to its counter. </summary>
public sealed class BotMetricsTests
{
    [Fact]
    public void Each_method_increments_its_own_counter()
    {
        var services = new ServiceCollection();
        services.AddMetrics();
        using var provider = services.BuildServiceProvider();
        var meterFactory = provider.GetRequiredService<IMeterFactory>();

        using var metrics = new BotMetrics(meterFactory);
        using var received = new MetricCollector<long>(meterFactory, BotMetrics.MeterName, "gcb.updates.received");
        using var cycles = new MetricCollector<long>(meterFactory, BotMetrics.MeterName, "gcb.polling.cycles");
        using var errors = new MetricCollector<long>(meterFactory, BotMetrics.MeterName, "gcb.polling.errors");
        using var sendFailures = new MetricCollector<long>(meterFactory, BotMetrics.MeterName, "gcb.send.failures");

        metrics.UpdateReceived();
        metrics.UpdateReceived();
        metrics.PollingCycle();
        metrics.PollingError();
        metrics.SendFailure();

        Assert.Equal(2, received.GetMeasurementSnapshot().Sum(m => m.Value));
        Assert.Equal(1, cycles.GetMeasurementSnapshot().Sum(m => m.Value));
        Assert.Equal(1, errors.GetMeasurementSnapshot().Sum(m => m.Value));
        Assert.Equal(1, sendFailures.GetMeasurementSnapshot().Sum(m => m.Value));
    }
}
