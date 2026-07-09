using Gcb.Api.Startup;
using Gcb.Core.Agent;
using Gcb.Core.Configuration;
using Gcb.Core.History;
using Gcb.Core.Observability;
using Gcb.Core.Outbox;
using Gcb.Core.Processing;
using Gcb.Core.Updates;
using Gcb.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenTelemetry.Metrics;
using Telegram.Bot;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddOptions<TelegramOptions>()
    .Bind(builder.Configuration.GetSection(TelegramOptions.SectionName));

builder.Services
    .AddOptions<ProcessingOptions>()
    .Bind(builder.Configuration.GetSection(ProcessingOptions.SectionName));

builder.Services
    .AddOptions<AgentOptions>()
    .Bind(builder.Configuration.GetSection(AgentOptions.SectionName));

builder.Services
    .AddOptions<OutboxOptions>()
    .Bind(builder.Configuration.GetSection(OutboxOptions.SectionName));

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
builder.Services.AddScoped<IOutboxStore, PostgresOutboxStore>();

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
builder.Services.AddScoped<AgentProcessingStage>();

// The chat participant agent: the shared provider-client builder, this agent's factory, and the turn owner. The
// agent framework client is built once from configuration; a missing provider key fails loud at resolution.
builder.Services.AddSingleton(sp =>
{
    var options = sp.GetRequiredService<IOptions<AgentOptions>>().Value;
    return new ProviderClientBuilder(new ProviderCredentials
    {
        GroqApiKey = RequireKey(options.GroqApiKey, nameof(AgentOptions.GroqApiKey)),
        OpenRouterApiKey = RequireKey(options.OpenRouterApiKey, nameof(AgentOptions.OpenRouterApiKey)),
    });
});
builder.Services.AddSingleton(sp =>
{
    var options = sp.GetRequiredService<IOptions<AgentOptions>>().Value;
    return new ChatParticipantAgentFactory(
        sp.GetRequiredService<ProviderClientBuilder>(),
        new ChatParticipantAgentSettings
        {
            Model = options.Model,
            SummarizerModel = options.SummarizerModel,
            CompactionMessageThreshold = options.CompactionMessageThreshold,
        });
});
builder.Services.AddSingleton<IChatParticipant>(sp =>
    new ChatParticipant(sp.GetRequiredService<ChatParticipantAgentFactory>().Create()));
builder.Services.AddScoped<IAgent>(sp =>
{
    var options = sp.GetRequiredService<IOptions<AgentOptions>>().Value;
    return new ChatAgent(
        sp.GetRequiredService<IChatParticipant>(),
        sp.GetRequiredService<IChatContextStore>(),
        options.Model,
        options.CallTimeout,
        sp.GetRequiredService<ILogger<ChatAgent>>());
});

// Outbox: enqueuing a reply persists it and wakes the worker, which sends it to Telegram via the ingestion client.
// The signal and sender are shared; the response sender and store are per-scope like the other stores.
builder.Services.AddSingleton<OutboxSignal>();
builder.Services.AddSingleton<OutboxSender>();
builder.Services.AddScoped<IBotResponseSender, OutboxResponseSender>();
builder.Services.AddHostedService<OutboxWorker>();

// Placeholder seam filled by a later change (chat-history read); no behaviour yet.
builder.Services.AddSingleton<IChatHistoryReader, NullChatHistoryReader>();

// Registered before UpdateReceiver so a missing or rejected token aborts startup before polling begins.
builder.Services.AddHostedService<TokenVerificationService>();
builder.Services.AddHostedService<UpdateReceiver>();
builder.Services.AddHostedService<ProcessingLoop>();

var app = builder.Build();

app.MapHealthChecks("/health");
app.MapPrometheusScrapingEndpoint(); // exposes /metrics

app.Run();

// Fails startup loud when a required provider API key is missing, rather than deferring to an opaque 401 at call time.
static string RequireKey(string value, string name) =>
    string.IsNullOrWhiteSpace(value)
        ? throw new InvalidOperationException($"Agent provider key is missing. Set '{AgentOptions.SectionName}:{name}'.")
        : value;

/// <summary> Exposed so integration tests can host the app via <c>WebApplicationFactory</c>. </summary>
public partial class Program;
