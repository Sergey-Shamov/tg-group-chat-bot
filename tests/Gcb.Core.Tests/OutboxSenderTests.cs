using System.Diagnostics.Metrics;
using Gcb.Core.Configuration;
using Gcb.Core.Observability;
using Gcb.Core.Outbox;
using Gcb.Core.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;

namespace Gcb.Core.Tests;

/// <summary> Delivering one reply: sent-and-deleted on success, dropped on permanent failure, kept on transient. </summary>
public sealed class OutboxSenderTests
{
    private static readonly OutboxMessage Message = new() { Id = 7, ChatId = 42, Text = "hi" };

    [Fact]
    public async Task Successful_send_deletes_the_reply()
    {
        var store = new FakeOutboxStore();
        store.Seed(chatId: 42, "hi");
        var client = new FakeTelegramBotClient();
        var (sender, _) = Sender(client);

        var result = await sender.DeliverAsync(store, Message, CancellationToken.None);

        Assert.Equal(DeliveryResult.Sent, result);
        Assert.Equal(1, client.SendCount);
        Assert.Equal([7], store.Deleted);
    }

    [Fact]
    public async Task Permanent_failure_drops_the_reply_and_counts_a_skipped_send()
    {
        var store = new FakeOutboxStore();
        var client = new FakeTelegramBotClient { SendThrows = ApiError(403, "bot was blocked by the user") };
        var (sender, sendFailures) = Sender(client);

        var result = await sender.DeliverAsync(store, Message, CancellationToken.None);

        Assert.Equal(DeliveryResult.Dropped, result);
        Assert.Equal([7], store.Deleted);
        Assert.Equal(1, sendFailures.GetMeasurementSnapshot().Sum(m => m.Value));
    }

    [Fact]
    public async Task Transient_failure_keeps_the_reply_and_does_not_count_a_skipped_send()
    {
        var store = new FakeOutboxStore();
        var client = new FakeTelegramBotClient { SendThrows = ApiError(500, "internal server error") };
        var clock = new FakeTimeProvider();
        var (sender, sendFailures) = Sender(client, clock);

        var task = sender.DeliverAsync(store, Message, CancellationToken.None);
        clock.Advance(TimeSpan.FromSeconds(2)); // Let the transient backoff elapse.
        var result = await task;

        Assert.Equal(DeliveryResult.Retry, result);
        Assert.Empty(store.Deleted);
        Assert.Equal(0, sendFailures.GetMeasurementSnapshot().Sum(m => m.Value));
    }

    [Fact]
    public async Task Rate_limit_keeps_the_reply_and_waits_the_reported_delay()
    {
        var store = new FakeOutboxStore();
        var client = new FakeTelegramBotClient { SendThrows = RateLimited(retryAfterSeconds: 30) };
        var clock = new FakeTimeProvider();
        var (sender, _) = Sender(client, clock);

        var task = sender.DeliverAsync(store, Message, CancellationToken.None);

        // Not yet elapsed: still waiting out the retry-after window.
        clock.Advance(TimeSpan.FromSeconds(29));
        Assert.False(task.IsCompleted);

        // Past the reported delay (plus the cushion): the attempt returns for retry, nothing deleted.
        clock.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(DeliveryResult.Retry, await task);
        Assert.Empty(store.Deleted);
    }

    private static (OutboxSender Sender, MetricCollector<long> SendFailures) Sender(
        FakeTelegramBotClient client, FakeTimeProvider? clock = null)
    {
        var services = new ServiceCollection();
        services.AddMetrics();
        var provider = services.BuildServiceProvider();
        var meterFactory = provider.GetRequiredService<IMeterFactory>();
        var metrics = new BotMetrics(meterFactory);
        var sendFailures = new MetricCollector<long>(meterFactory, BotMetrics.MeterName, "gcb.send.failures");

        var sender = new OutboxSender(
            client,
            metrics,
            clock ?? new FakeTimeProvider(),
            Options.Create(new OutboxOptions()),
            NullLogger<OutboxSender>.Instance);
        return (sender, sendFailures);
    }

    private static ApiRequestException ApiError(int code, string message) => new(message, code);

    private static ApiRequestException RateLimited(int retryAfterSeconds) =>
        new("Too Many Requests", 429, new ResponseParameters { RetryAfter = retryAfterSeconds });
}
