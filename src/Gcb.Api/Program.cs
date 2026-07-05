using Gcb.Api.Startup;
using Gcb.Core.Configuration;
using Gcb.Core.Observability;
using Gcb.Core.Updates;
using Gcb.Database;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry.Metrics;
using Telegram.Bot;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddOptions<TelegramOptions>()
    .Bind(builder.Configuration.GetSection(TelegramOptions.SectionName));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<BotMetrics>();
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

// Registered before UpdateReceiver so a missing or rejected token aborts startup before polling begins.
builder.Services.AddHostedService<TokenVerificationService>();
builder.Services.AddHostedService<UpdateReceiver>();

var app = builder.Build();

app.MapHealthChecks("/health");
app.MapPrometheusScrapingEndpoint(); // exposes /metrics

app.Run();

/// <summary> Exposed so integration tests can host the app via <c>WebApplicationFactory</c>. </summary>
public partial class Program;
