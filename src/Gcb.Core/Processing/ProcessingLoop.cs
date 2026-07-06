using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Gcb.Core.Processing;

/// <summary>
///     Drives processing. Each iteration resolves a fresh <see cref="IChatUpdatesProcessor"/> from a new scope and asks
///     it to process one chat; when none is claimable, waits until an update is ingested or the nearest deferral
///     elapses, then resumes. All the work lives in the processor; the loop only owns iteration and the idle wait.
/// </summary>
public sealed class ProcessingLoop(
    IServiceScopeFactory scopeFactory,
    ProcessingSignal signal,
    ILogger<ProcessingLoop> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Processing loop started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var processor = scope.ServiceProvider.GetRequiredService<IChatUpdatesProcessor>();

            if (await processor.TryProcessAsync(stoppingToken))
            {
                continue;
            }

            var timeout = await processor.GetTimeoutToNextDelayedChatAsync(stoppingToken);
            try
            {
                await signal.WaitAsync(timeout, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Shutting down.
            }
        }
    }
}
