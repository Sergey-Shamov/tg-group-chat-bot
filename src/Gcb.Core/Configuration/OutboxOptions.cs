using System.Diagnostics.CodeAnalysis;

namespace Gcb.Core.Configuration;

/// <summary> Configuration for the outbox worker's timing. </summary>
[ExcludeFromCodeCoverage]
public sealed class OutboxOptions
{
    /// <summary> Configuration section name these options bind to. </summary>
    public const string SectionName = "Outbox";

    /// <summary> Upper bound on how long the worker waits while the queue is empty, so a missed wake cannot stall delivery. </summary>
    public TimeSpan IdleSafetyTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary> How long the worker waits before retrying a reply after a transient send failure. </summary>
    public TimeSpan TransientRetryDelay { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary> A small cushion added to a rate limit's reported retry delay before retrying. </summary>
    public TimeSpan RetryAfterCushion { get; init; } = TimeSpan.FromMilliseconds(500);
}
