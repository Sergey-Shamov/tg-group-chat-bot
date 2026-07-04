using GroupChatBot.Configuration;
using GroupChatBot.Startup;
using GroupChatBot.Updates;
using Telegram.Bot;

var builder = Host.CreateApplicationBuilder(args);

builder.Services
    .AddOptions<TelegramOptions>()
    .Bind(builder.Configuration.GetSection(TelegramOptions.SectionName));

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

var host = builder.Build();
host.Run();
