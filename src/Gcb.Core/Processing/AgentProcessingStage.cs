using Gcb.Core.Agent;
using Gcb.Core.Configuration;
using Gcb.Core.Outbox;
using Gcb.Core.Updates;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gcb.Core.Processing;

/// <summary>
///     Processes a claimed chat by running the agent over the batch's updates and its ongoing context, then
///     acting on the outcome: on a reply, enqueues the text to the outbox and completes the claim recording the
///     reply; on silence, completes the claim with no reply; when the agent could not complete the turn, defers
///     the chat and leaves its updates for a later retry. Runs under the caller's deadline token.
/// </summary>
public sealed class AgentProcessingStage(
    IMessageStore store,
    IChatHistoryReader historyReader,
    IAgent agent,
    IBotResponseSender responseSender,
    TimeProvider timeProvider,
    IOptions<ProcessingOptions> options,
    ILogger<AgentProcessingStage> logger)
{
    private readonly ProcessingOptions _options = options.Value;
    private readonly TimeSpan _historyWindow = options.Value.ActivityWindow;

    /// <summary> Runs the agent for the batch and applies its outcome (enqueue and complete, or defer). </summary>
    public async Task ProcessAsync(ClaimedBatch batch, CancellationToken cancellationToken)
    {
        // The history read seam depends only on the ongoing context in this change, so it stays a no-op.
        var history = await historyReader.ReadRecentAsync(batch.ChatId, _historyWindow, cancellationToken);
        var outcome = await agent.ConsiderAsync(batch, history, cancellationToken);

        if (!outcome.Completed)
        {
            // The agent could not complete the turn (provider failure/timeout): defer for retry, keep the updates.
            var delayedUntil = timeProvider.GetUtcNow() + _options.DeferDelay;
            await store.DeferAsync(batch.ChatId, delayedUntil, cancellationToken);
            logger.LogInformation("Agent did not complete for chat {ChatId}; deferred until {DelayedUntil:o}.", batch.ChatId, delayedUntil);
            return;
        }

        if (outcome.Decision.Reply)
        {
            await responseSender.EnqueueAsync(batch.ChatId, outcome.Decision.Text!, cancellationToken);
        }

        // Completion records the turn's member messages plus the bot reply (when one was produced) and releases the chat.
        await store.CompleteAsync(batch, outcome.BotReply, cancellationToken);
    }
}
