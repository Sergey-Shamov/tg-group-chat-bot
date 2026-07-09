using System.Diagnostics.CodeAnalysis;
using Gcb.Core.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gcb.Core.Outbox;

/// <summary>
///     Background service that delivers queued replies to Telegram. Each iteration takes the oldest queued reply
///     and hands it to <see cref="OutboxSender"/>, which sends and removes it (or drops/retries it on failure). When
///     the queue is empty it waits on the wake signal, bounded by a safety timeout, rather than polling the store.
///     The delivery logic lives in the sender; this is the host loop around it.
/// </summary>
[ExcludeFromCodeCoverage] // Thin background-service loop; the delivery decision it drives is covered via OutboxSender.
public sealed class OutboxWorker(
    IServiceScopeFactory scopeFactory,
    OutboxSender sender,
    OutboxSignal signal,
    IOptions<OutboxOptions> options,
    ILogger<OutboxWorker> logger) : BackgroundService
{
    private readonly OutboxOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Outbox worker started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            OutboxMessage? message;
            await using (var scope = scopeFactory.CreateAsyncScope())
            {
                var store = scope.ServiceProvider.GetRequiredService<IOutboxStore>();
                message = await store.PeekOldestAsync(stoppingToken);

                if (message is not null)
                {
                    await sender.DeliverAsync(store, message, stoppingToken);
                }
            }

            if (message is null)
            {
                // Nothing to send: wait until a reply is enqueued or the safety timeout elapses.
                try
                {
                    await signal.WaitAsync(_options.IdleSafetyTimeout, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    // Shutting down.
                }
            }
        }
    }
}
