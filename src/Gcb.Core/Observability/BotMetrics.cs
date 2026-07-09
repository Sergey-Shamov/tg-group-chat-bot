using System.Diagnostics.Metrics;

namespace Gcb.Core.Observability;

/// <summary>
///     The bot's metrics: counters for updates received, polling cycles, and polling errors.
///     Recorded through a <see cref="Meter"/> so any OpenTelemetry exporter can collect them.
/// </summary>
public sealed class BotMetrics : IDisposable
{
    /// <summary> Meter name the OpenTelemetry SDK subscribes to. </summary>
    public const string MeterName = "Gcb.Bot";

    private readonly Meter _meter;
    private readonly Counter<long> _updatesReceived;
    private readonly Counter<long> _pollingCycles;
    private readonly Counter<long> _pollingErrors;
    private readonly Counter<long> _sendFailures;

    public BotMetrics(IMeterFactory meterFactory)
    {
        _meter = meterFactory.Create(MeterName);
        _updatesReceived = _meter.CreateCounter<long>(
            "gcb.updates.received",
            unit: "{update}",
            description: "Updates received from Telegram.");
        _pollingCycles = _meter.CreateCounter<long>(
            "gcb.polling.cycles",
            unit: "{cycle}",
            description: "Completed polling cycles.");
        _pollingErrors = _meter.CreateCounter<long>(
            "gcb.polling.errors",
            unit: "{error}",
            description: "Failed attempts to fetch updates.");
        _sendFailures = _meter.CreateCounter<long>(
            "gcb.send.failures",
            unit: "{reply}",
            description: "Replies dropped without being delivered (not retried).");
    }

    /// <summary> Records one update received from Telegram. </summary>
    public void UpdateReceived() => _updatesReceived.Add(1);

    /// <summary> Records one completed polling cycle. </summary>
    public void PollingCycle() => _pollingCycles.Add(1);

    /// <summary> Records one failed attempt to fetch updates. </summary>
    public void PollingError() => _pollingErrors.Add(1);

    /// <summary> Records one reply skipped: dropped as permanently undeliverable and not retried. </summary>
    public void SendFailure() => _sendFailures.Add(1);

    public void Dispose() => _meter.Dispose();
}
