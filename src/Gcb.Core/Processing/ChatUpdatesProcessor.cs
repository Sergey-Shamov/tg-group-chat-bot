using Gcb.Core.Configuration;
using Gcb.Core.Updates;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gcb.Core.Processing;

/// <summary>
///     One unit of processing work, resolved fresh per loop iteration so its scoped dependencies (the store) live only
///     for that iteration. Claims a chat and processes or defers it, and computes how long the loop may idle when there
///     is nothing to claim.
/// </summary>
public interface IChatUpdatesProcessor
{
    /// <summary> Claims one chat and processes or defers it. Returns true if a chat was claimed, false if none was available. </summary>
    Task<bool> TryProcessAsync(CancellationToken cancellationToken);

    /// <summary> How long the loop may wait before a deferred chat becomes claimable, bounded by the idle safety timeout. </summary>
    Task<TimeSpan> GetTimeoutToNextDelayedChatAsync(CancellationToken cancellationToken);
}

/// <inheritdoc />
public sealed class ChatUpdatesProcessor(
    IMessageStore store,
    ProcessingDecisionMaker decisionMaker,
    AgentProcessingStage stage,
    TimeProvider timeProvider,
    IOptions<ProcessingOptions> options,
    ILogger<ChatUpdatesProcessor> logger) : IChatUpdatesProcessor
{
    private readonly ProcessingOptions _options = options.Value;

    public async Task<bool> TryProcessAsync(CancellationToken cancellationToken)
    {
        var batch = await store.ClaimAsync(cancellationToken);
        if (batch is null)
        {
            return false;
        }

        // Bound the claim by its lease: work and store writes stop at the deadline, so nothing is written past the lease.
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(_options.ProcessingDeadline);

        try
        {
            if (decisionMaker.Decide(batch) == ProcessingDecision.Defer)
            {
                var delayedUntil = timeProvider.GetUtcNow() + _options.DeferDelay;
                await store.DeferAsync(batch.ChatId, delayedUntil, deadline.Token);
                logger.LogInformation("Deferred chat {ChatId} until {DelayedUntil:o}.", batch.ChatId, delayedUntil);
            }
            else
            {
                logger.LogInformation("Selected chat {ChatId} for processing.", batch.ChatId);
                await stage.ProcessAsync(batch, deadline.Token);
            }
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            // The claim outran its lease. Make no store write: leave the lock to expire and the updates in place.
            logger.LogWarning("Claim for chat {ChatId} exceeded its lease; leaving it to be reclaimed.", batch.ChatId);
        }

        return true;
    }

    public async Task<TimeSpan> GetTimeoutToNextDelayedChatAsync(CancellationToken cancellationToken)
    {
        var nearest = await store.NearestDeferralAsync(cancellationToken);
        if (nearest is not { } instant)
        {
            return _options.IdleSafetyTimeout;
        }

        var untilDeferral = instant - timeProvider.GetUtcNow();
        if (untilDeferral <= TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        return untilDeferral < _options.IdleSafetyTimeout ? untilDeferral : _options.IdleSafetyTimeout;
    }
}
