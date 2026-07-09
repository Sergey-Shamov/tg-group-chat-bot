using Gcb.Core.Configuration;
using Gcb.Core.Observability;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Exceptions;

namespace Gcb.Core.Outbox;

/// <summary> What happened to a delivery attempt, so the worker knows whether the reply left the queue. </summary>
public enum DeliveryResult
{
    /// <summary> The reply was sent and removed from the outbox. </summary>
    Sent,

    /// <summary> The reply could not be delivered and was dropped (counted as a skipped send). </summary>
    Dropped,

    /// <summary> The send failed transiently; the reply stays queued to retry after a backoff. </summary>
    Retry,
}

/// <summary>
///     Delivers a single queued reply to Telegram: sends it via the bot client and deletes it on success, drops it
///     on a permanent failure (counting a skipped send), and leaves it queued on a transient failure. Rate-limit and
///     transient failures wait before returning so the worker's next attempt is paced. The delivery decision is here,
///     separate from the worker's host loop, so it can be exercised without a running background service.
/// </summary>
public sealed class OutboxSender(
    ITelegramBotClient client,
    BotMetrics metrics,
    TimeProvider timeProvider,
    IOptions<OutboxOptions> options,
    ILogger<OutboxSender> logger)
{
    private const int TooManyRequests = 429;
    private readonly OutboxOptions _options = options.Value;

    /// <summary> Attempts to deliver one reply and reports whether it was sent, dropped, or should be retried. </summary>
    public async Task<DeliveryResult> DeliverAsync(IOutboxStore store, OutboxMessage message, CancellationToken cancellationToken)
    {
        try
        {
            logger.LogInformation("Sending reply to chat {ChatId}.", message.ChatId);
            await client.SendMessage(message.ChatId, message.Text, cancellationToken: cancellationToken);
            await store.DeleteAsync(message.Id, cancellationToken);
            return DeliveryResult.Sent;
        }
        catch (ApiRequestException ex) when (ex.ErrorCode == TooManyRequests)
        {
            // Rate limited: keep the reply, wait at least the reported delay, then let the worker retry.
            var delay = RetryAfter(ex);
            logger.LogWarning("Send for chat {ChatId} was rate limited; waiting {Delay} before retry.", message.ChatId, delay);
            await DelayAsync(delay, cancellationToken);
            return DeliveryResult.Retry;
        }
        catch (ApiRequestException ex) when (IsPermanent(ex.ErrorCode))
        {
            // The Bot API will reject this reply on every attempt: drop it so the queue keeps moving.
            metrics.SendFailure();
            logger.LogWarning(ex, "Send for chat {ChatId} failed permanently ({Code}); dropping the reply.", message.ChatId, ex.ErrorCode);
            await store.DeleteAsync(message.Id, cancellationToken);
            return DeliveryResult.Dropped;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Transient (server error, network, timeout): keep the reply and back off before the next attempt.
            logger.LogWarning(ex, "Send for chat {ChatId} failed transiently; will retry.", message.ChatId);
            await DelayAsync(_options.TransientRetryDelay, cancellationToken);
            return DeliveryResult.Retry;
        }
    }

    // 4xx other than 429 is permanent (bad request, chat not found, bot blocked); 429 and 5xx are transient.
    private static bool IsPermanent(int errorCode) => errorCode is >= 400 and < 500 and not TooManyRequests;

    private TimeSpan RetryAfter(ApiRequestException ex)
    {
        var seconds = ex.Parameters?.RetryAfter ?? 0;
        var reported = seconds > 0 ? TimeSpan.FromSeconds(seconds) : _options.TransientRetryDelay;
        // A small fixed cushion beyond the reported delay avoids retrying the instant the window opens.
        return reported + _options.RetryAfterCushion;
    }

    private Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken) =>
        Task.Delay(delay, timeProvider, cancellationToken);
}
