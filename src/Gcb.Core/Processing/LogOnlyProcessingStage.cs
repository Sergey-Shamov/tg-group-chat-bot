using Gcb.Core.Configuration;
using Gcb.Core.Updates;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gcb.Core.Processing;

/// <summary>
///     Processes a claimed chat by logging what it would do — no agent runs and no message is sent — then completes
///     the claim so the processed updates are removed and the chat released. The placeholder seams (history read,
///     agent) are invoked but do nothing. Runs under the caller's deadline token; completing the claim is the last act.
/// </summary>
public sealed class LogOnlyProcessingStage(
    IMessageStore store,
    IChatHistoryReader historyReader,
    IAgent agent,
    IOptions<ProcessingOptions> options,
    ILogger<LogOnlyProcessingStage> logger)
{
    private readonly TimeSpan _historyWindow = options.Value.ActivityWindow;

    /// <summary> Logs the batch, runs the (no-op) seams, and completes the claim. </summary>
    public async Task ProcessAsync(ClaimedBatch batch, CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Would process {UpdateCount} update(s) for chat {ChatId}: {UpdateIds}.",
            batch.Updates.Count,
            batch.ChatId,
            string.Join(", ", batch.Updates.Select(update => update.Update.UpdateId)));

        // Placeholder seams: fetch context and let the agent consider it. Both are no-ops in this change.
        var history = await historyReader.ReadRecentAsync(batch.ChatId, _historyWindow, cancellationToken);
        await agent.ConsiderAsync(batch, history, cancellationToken);

        // Log-only: no agent, so no bot reply. Completion records the turn's member messages to history.
        await store.CompleteAsync(batch, botReply: null, cancellationToken);
    }
}
