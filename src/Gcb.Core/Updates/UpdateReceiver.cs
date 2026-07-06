using Gcb.Core.Configuration;
using Gcb.Core.Observability;
using Gcb.Core.Processing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Retry;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace Gcb.Core.Updates;

/// <summary>
///     Background service that long-polls the Telegram Bot API for updates, persists each message update to the
///     message store, and logs it. Persists the offset after each update so handled updates are not reprocessed,
///     and retries transient failures.
/// </summary>
public sealed class UpdateReceiver(
    ITelegramBotClient client,
    OffsetStore offsetStore,
    IServiceScopeFactory scopeFactory,
    BotMetrics metrics,
    ProcessingSignal processingSignal,
    IOptions<TelegramOptions> options,
    ILogger<UpdateReceiver> logger) : BackgroundService
{
    private readonly int _timeoutSeconds = options.Value.LongPollTimeoutSeconds;

    private readonly ResiliencePipeline _retryPipeline = new ResiliencePipelineBuilder()
        .AddRetry(new RetryStrategyOptions
        {
            MaxRetryAttempts = int.MaxValue,
            BackoffType = DelayBackoffType.Exponential,
            UseJitter = true,
            Delay = TimeSpan.FromSeconds(1),
            MaxDelay = TimeSpan.FromSeconds(30),
            OnRetry = args =>
            {
                metrics.PollingError();
                logger.LogWarning(
                    args.Outcome.Exception,
                    "Transient failure receiving updates; retry {Attempt} in {Delay}.",
                    args.AttemptNumber,
                    args.RetryDelay);
                return ValueTask.CompletedTask;
            },
        })
        .Build();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var offset = await offsetStore.ReadAsync(stoppingToken);
        logger.LogInformation("Receiving updates from offset {Offset}.", offset?.ToString() ?? "(fresh)");

        while (!stoppingToken.IsCancellationRequested)
        {
            var updates = await _retryPipeline.ExecuteAsync(
                async token => await client.GetUpdates(
                    offset: offset,
                    limit: null,
                    timeout: _timeoutSeconds,
                    allowedUpdates: null,
                    cancellationToken: token),
                stoppingToken);

            metrics.PollingCycle();

            if (updates.Length > 0)
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var store = scope.ServiceProvider.GetRequiredService<IMessageStore>();

                foreach (var update in updates)
                {
                    metrics.UpdateReceived();
                    await HandleAsync(store, update, stoppingToken);
                    offset = update.Id + 1;
                    await offsetStore.WriteAsync(offset.Value, stoppingToken);
                }
            }
        }
    }

    /// <summary> Persists a message update to the store and logs it; other update types are logged as received. </summary>
    private async Task HandleAsync(IMessageStore store, Update update, CancellationToken cancellationToken)
    {
        var mapped = ChatUpdateMapper.Map(update);
        if (mapped is null)
        {
            logger.LogInformation("Received non-message update {UpdateId} of type {Type}.", update.Id, update.Type);
            return;
        }

        await store.AppendAsync(mapped, cancellationToken);

        // Wake the processing loop: fresh activity may make this chat ready (or a mention may preempt its deferral).
        processingSignal.Signal();

        logger.LogInformation(
            "Persisted update {UpdateId} in chat {ChatId} from {Sender} at {Timestamp:o}.",
            mapped.UpdateId,
            mapped.ChatId,
            mapped.SenderUsername ?? mapped.SenderId?.ToString() ?? "unknown",
            mapped.MessageTimestamp);
    }
}
