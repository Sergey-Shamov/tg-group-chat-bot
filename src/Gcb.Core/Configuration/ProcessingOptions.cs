using System.Diagnostics.CodeAnalysis;

namespace Gcb.Core.Configuration;

/// <summary> Configuration for the processing loop: when a chat is too active to process, how long to defer it, and how a claim is leased. </summary>
[ExcludeFromCodeCoverage]
public sealed class ProcessingOptions
{
    /// <summary> Configuration section name these options bind to. </summary>
    public const string SectionName = "Processing";

    /// <summary> A chat is too active when the average gap between its recent messages is below this. Below it, processing is deferred to wait for a lull. </summary>
    public TimeSpan TooActiveAverageGap { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary> How far ahead a too-active chat's next processing attempt is pushed when it is deferred. </summary>
    public TimeSpan DeferDelay { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary> The longest a chat's oldest pending update may wait before it is processed regardless of activity. </summary>
    public TimeSpan MaxWait { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary> How recent a message counts as part of the activity window used to measure the average gap. </summary>
    public TimeSpan ActivityWindow { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary> How long a claim keeps a chat exclusive; a lock older than this is treated as free so a stranded chat recovers. Must exceed worst-case processing time. </summary>
    public TimeSpan LockTimeout { get; init; } = TimeSpan.FromMinutes(2);

    /// <summary> How far the processing deadline sits below <see cref="LockTimeout"/>, so a healthy worker completes and releases inside its lease. </summary>
    public TimeSpan LockTimeoutMargin { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary> Upper bound on how long the loop sleeps while idle, so a missed wake signal cannot wedge it. </summary>
    public TimeSpan IdleSafetyTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary> The processing deadline: the lease minus its margin. A claim runs under this and makes no store write past it. </summary>
    public TimeSpan ProcessingDeadline => LockTimeout - LockTimeoutMargin;
}
