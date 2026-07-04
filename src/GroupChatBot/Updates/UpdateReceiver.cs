using GroupChatBot.Configuration;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Retry;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace GroupChatBot.Updates;

/// <summary>
///     Background service that long-polls the Telegram Bot API for updates and logs received text messages.
///     Persists the offset after each update so handled updates are not reprocessed, and retries transient failures.
/// </summary>
public sealed class UpdateReceiver(
    ITelegramBotClient client,
    OffsetStore offsetStore,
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

            foreach (var update in updates)
            {
                Handle(update);
                offset = update.Id + 1;
                await offsetStore.WriteAsync(offset.Value, stoppingToken);
            }
        }
    }

    /// <summary> Logs a text message; other update types are recorded as received without message content. </summary>
    private void Handle(Update update)
    {
        var message = update.Message;
        if (message?.Text is { } text)
        {
            logger.LogInformation(
                "Message in chat {ChatId} from {Sender} at {Timestamp:o}: {Text}",
                message.Chat.Id,
                message.From?.Username ?? message.From?.Id.ToString() ?? "unknown",
                message.Date,
                text);
        }
        else
        {
            logger.LogInformation("Received non-text update {UpdateId} of type {Type}.", update.Id, update.Type);
        }
    }
}
