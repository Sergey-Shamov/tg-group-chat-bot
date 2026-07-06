using Gcb.Api.Startup;
using Gcb.Core.Configuration;
using Gcb.Core.History;
using Gcb.Core.Observability;
using Gcb.Core.Processing;
using Gcb.Core.Updates;
using Gcb.Database;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry.Metrics;
using Telegram.Bot;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddOptions<TelegramOptions>()
    .Bind(builder.Configuration.GetSection(TelegramOptions.SectionName));

builder.Services
    .AddOptions<ProcessingOptions>()
    .Bind(builder.Configuration.GetSection(ProcessingOptions.SectionName));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<BotMetrics>();
builder.Services.AddSingleton<BotIdentity>();
builder.Services.AddHealthChecks();

// Record the bot's meter; the Prometheus exporter exposes it at /metrics for Prometheus to scrape.
builder.Services
    .AddOpenTelemetry()
    .WithMetrics(metrics => metrics
        .AddMeter(BotMetrics.MeterName)
        .AddPrometheusExporter());

var connectionString = builder.Configuration.GetConnectionString("MessageStore")
    ?? throw new InvalidOperationException("Missing connection string 'ConnectionStrings:MessageStore'.");
builder.Services.AddDbContext<MessageStoreDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddScoped<IMessageStore, PostgresMessageStore>();
builder.Services.AddScoped<IChatContextStore, PostgresChatContextStore>();

builder.Services.AddSingleton<ITelegramBotClient>(sp =>
{
    var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<TelegramOptions>>().Value;
    if (string.IsNullOrWhiteSpace(options.BotToken))
    {
        throw new InvalidOperationException(
            $"Telegram bot token is missing. Set '{TelegramOptions.SectionName}:{nameof(TelegramOptions.BotToken)}'.");
    }

    return new TelegramBotClient(options.BotToken);
});

builder.Services.AddSingleton<OffsetStore>();

// Processing: the wake signal is shared between ingest and the loop; the processor and its parts are resolved per iteration scope.
builder.Services.AddSingleton<ProcessingSignal>();
builder.Services.AddScoped<IChatUpdatesProcessor, ChatUpdatesProcessor>();
builder.Services.AddScoped<ProcessingDecisionMaker>();
builder.Services.AddScoped<LogOnlyProcessingStage>();

// Placeholder seams filled by later changes (agent, chat-history, outbox); no behaviour yet.
builder.Services.AddSingleton<IChatHistoryReader, NullChatHistoryReader>();
builder.Services.AddSingleton<IAgent, NullAgent>();
builder.Services.AddSingleton<IBotResponseSender, NullBotResponseSender>();

// Registered before UpdateReceiver so a missing or rejected token aborts startup before polling begins.
builder.Services.AddHostedService<TokenVerificationService>();
builder.Services.AddHostedService<UpdateReceiver>();
builder.Services.AddHostedService<ProcessingLoop>();

var app = builder.Build();

app.MapHealthChecks("/health");
app.MapPrometheusScrapingEndpoint(); // exposes /metrics

app.Run();

/// <summary> Exposed so integration tests can host the app via <c>WebApplicationFactory</c>. </summary>
public partial class Program;
