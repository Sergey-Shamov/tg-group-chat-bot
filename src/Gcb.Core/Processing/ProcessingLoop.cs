using Gcb.Core.Configuration;
using Gcb.Core.Updates;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gcb.Core.Processing;

/// <summary>
///     Drives processing. Claims eligible chats and processes them back-to-back for as long as claims succeed; when
///     none is claimable, waits until an update is ingested or the nearest deferral elapses (bounded by a safety
///     timeout), then resumes. Each claim runs under a deadline a margin below its lease, so a healthy worker releases
///     inside its lease and a claim past its lease makes no store write.
/// </summary>
public sealed class ProcessingLoop(
    IServiceScopeFactory scopeFactory,
    ProcessingSignal signal,
    TimeProvider timeProvider,
    IOptions<ProcessingOptions> options,
    ILogger<ProcessingLoop> logger) : BackgroundService
{
    private readonly ProcessingOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Processing loop started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            var claimed = await TryProcessOneAsync(stoppingToken);
            if (!claimed)
            {
                await IdleAsync(stoppingToken);
            }
        }
    }

    /// <summary> Claims one chat and processes or defers it. Returns true if a chat was claimed, false if none was available. </summary>
    private async Task<bool> TryProcessOneAsync(CancellationToken stoppingToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IMessageStore>();

        var batch = await store.ClaimAsync(stoppingToken);
        if (batch is null)
        {
            return false;
        }

        // Bound the claim by its lease: work and store writes stop at the deadline, so nothing is written past the lease.
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        deadline.CancelAfter(_options.ProcessingDeadline);

        try
        {
            var decision = scope.ServiceProvider.GetRequiredService<ProcessingDecisionMaker>().Decide(batch);
            if (decision == ProcessingDecision.Defer)
            {
                var delayedUntil = timeProvider.GetUtcNow() + _options.DeferDelay;
                await store.DeferAsync(batch.ChatId, delayedUntil, deadline.Token);
                logger.LogInformation("Deferred chat {ChatId} until {DelayedUntil:o}.", batch.ChatId, delayedUntil);
            }
            else
            {
                var stage = scope.ServiceProvider.GetRequiredService<LogOnlyProcessingStage>();
                await stage.ProcessAsync(batch, deadline.Token);
            }
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested && !stoppingToken.IsCancellationRequested)
        {
            // The claim outran its lease. Make no store write: leave the lock to expire and the updates in place.
            logger.LogWarning("Claim for chat {ChatId} exceeded its lease; leaving it to be reclaimed.", batch.ChatId);
        }

        return true;
    }

    /// <summary> Waits until an update is ingested or the nearest deferral elapses, bounded by the idle safety timeout. </summary>
    private async Task IdleAsync(CancellationToken stoppingToken)
    {
        var wait = _options.IdleSafetyTimeout;

        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IMessageStore>();
            var nearest = await store.NearestDeferralAsync(stoppingToken);
            if (nearest is { } instant)
            {
                var untilDeferral = instant - timeProvider.GetUtcNow();
                if (untilDeferral < wait)
                {
                    wait = untilDeferral > TimeSpan.Zero ? untilDeferral : TimeSpan.Zero;
                }
            }
        }

        try
        {
            await signal.WaitAsync(wait, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }
    }
}
