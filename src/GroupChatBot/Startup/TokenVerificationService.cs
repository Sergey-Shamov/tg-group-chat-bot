using Telegram.Bot;

namespace GroupChatBot.Startup;

/// <summary>
///     Verifies the configured bot token against the Telegram Bot API on startup.
///     Throws to abort host startup when the token is missing or rejected.
/// </summary>
public sealed class TokenVerificationService(
    ITelegramBotClient client,
    ILogger<TokenVerificationService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            var me = await client.GetMe(cancellationToken);
            logger.LogInformation("Connected to Telegram as @{Username} (id {BotId}).", me.Username, me.Id);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("Telegram rejected the configured bot token.", ex);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
