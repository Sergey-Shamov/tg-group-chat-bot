using System.ClientModel;
using System.Diagnostics;
using System.Text.Json;
using Gcb.Core.History;
using Gcb.Core.Updates;
using Microsoft.Extensions.Logging;

namespace Gcb.Core.Agent;

/// <summary>
///     The chat participant agent turn: restores the chat's session from its ongoing context, runs the turn on
///     this batch's text updates, parses the decision, persists the updated session, and reports the outcome to
///     the stage. Restores a session only when its stored model tag matches the configured model; otherwise starts
///     fresh and logs a warning. A single model call is bounded by a timeout; a failed or timed-out call reports a
///     not-completed outcome without persisting, so the chat is retried rather than consumed.
/// </summary>
public sealed class ChatAgent(
    IChatParticipant participant,
    IChatContextStore contextStore,
    AgentModel model,
    TimeSpan callTimeout,
    ILogger<ChatAgent> logger) : IAgent
{
    private readonly string _modelId = model.ToModelId();

    /// <inheritdoc />
    public async Task<AgentOutcome> ConsiderAsync(
        ClaimedBatch batch, IReadOnlyList<ChatUpdate> history, CancellationToken cancellationToken)
    {
        var input = AgentInput.FromBatch(batch);
        if (input.Count == 0)
        {
            // Nothing to react to (no text messages this turn); complete without calling the model.
            return new AgentOutcome { Decision = AgentDecision.Silent, Completed = true };
        }

        var session = await RestoreOrCreateSessionAsync(batch.ChatId, cancellationToken);
        var userMessage = AgentInput.Serialize(input);

        string? rawDecision;
        try
        {
            logger.LogInformation("Running the agent for chat {ChatId} on {MessageCount} message(s).", batch.ChatId, input.Count);
            rawDecision = await RunBoundedAsync(session, userMessage, cancellationToken);
        }
        catch (Exception ex) when (IsProviderFailure(ex, cancellationToken))
        {
            // The chat is not consumed: report not-completed so the stage defers it for a later retry.
            logger.LogWarning(ex, "Agent call failed for chat {ChatId}; deferring for retry.", batch.ChatId);
            return AgentOutcome.NotCompleted;
        }

        var decision = AgentDecision.Parse(rawDecision);
        logger.LogInformation(
            "Agent decided for chat {ChatId}: {Decision}.", batch.ChatId, decision.Reply ? "reply" : "stay silent");

        // Persist the updated session before reporting success. A persist failure loses this turn's context but
        // still completes the turn — the next turn restores the last good session or starts fresh.
        await PersistSessionAsync(batch.ChatId, session, cancellationToken);

        return new AgentOutcome
        {
            Decision = decision,
            BotReply = decision.Reply ? BotReply(decision.Text!) : null,
            Completed = true,
        };
    }

    private async Task<ChatSession> RestoreOrCreateSessionAsync(long chatId, CancellationToken cancellationToken)
    {
        var stored = await contextStore.ReadAsync(chatId, cancellationToken);
        var envelope = ChatContextEnvelope.TryParse(stored);

        if (envelope is null)
        {
            if (!string.IsNullOrWhiteSpace(stored))
                logger.LogWarning("Stored context for chat {ChatId} is unreadable; starting a fresh session.", chatId);
            return await participant.CreateSessionAsync(cancellationToken);
        }

        if (envelope.ModelId != _modelId)
        {
            logger.LogWarning(
                "Stored context for chat {ChatId} was produced by model {StoredModel} but the configured model is " +
                "{ConfiguredModel}; starting a fresh session.", chatId, envelope.ModelId, _modelId);
            return await participant.CreateSessionAsync(cancellationToken);
        }

        try
        {
            return await participant.RestoreSessionAsync(envelope.Session, cancellationToken);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            logger.LogWarning(ex, "Stored session for chat {ChatId} could not be restored; starting fresh.", chatId);
            return await participant.CreateSessionAsync(cancellationToken);
        }
    }

    private async Task PersistSessionAsync(long chatId, ChatSession session, CancellationToken cancellationToken)
    {
        try
        {
            var serialized = await participant.SerializeSessionAsync(session, cancellationToken);
            var envelope = new ChatContextEnvelope { ModelId = _modelId, Session = serialized };
            await contextStore.WriteAsync(chatId, envelope.Serialize(), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Failed to persist context for chat {ChatId}; the turn still completes.", chatId);
        }
    }

    private async Task<string?> RunBoundedAsync(ChatSession session, string userMessage, CancellationToken cancellationToken)
    {
        using var timeoutSource = new CancellationTokenSource(callTimeout);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(timeoutSource.Token, cancellationToken);
        var stopwatch = Stopwatch.StartNew();
        try
        {
            return await participant.RunAsync(session, userMessage, linked.Token);
        }
        finally
        {
            logger.LogInformation("Agent call finished in {ElapsedMs} ms.", stopwatch.ElapsedMilliseconds);
        }
    }

    // A provider fault or a timeout (our timeout source fired, not the caller's deadline). The caller's own
    // cancellation is not swallowed — it propagates so the stage honours the processing deadline.
    private static bool IsProviderFailure(Exception ex, CancellationToken cancellationToken) =>
        ex is ClientResultException ||
        (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested);

    private static ChatHistoryMessage BotReply(string text) =>
        new() { Sender = MessageSender.Bot, Text = text, Timestamp = null };
}
