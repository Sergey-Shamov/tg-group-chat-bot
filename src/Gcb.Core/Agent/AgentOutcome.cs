using Gcb.Core.History;

namespace Gcb.Core.Agent;

/// <summary>
///     The result of an agent turn handed back to the processing stage: the decision, the bot reply to record
///     (when replying), and whether the turn completed. The agent does not enqueue or complete — the stage does.
/// </summary>
public sealed record AgentOutcome
{
    /// <summary> The agent's decision for the turn. </summary>
    public required AgentDecision Decision { get; init; }

    /// <summary> The bot reply to record for the turn when the agent replied; null otherwise. </summary>
    public ChatHistoryMessage? BotReply { get; init; }

    /// <summary>
    ///     Whether the turn completed. False when the agent's call failed or timed out, signalling the stage to
    ///     defer the chat for a later retry rather than complete the claim.
    /// </summary>
    public required bool Completed { get; init; }

    /// <summary> The outcome for a turn the agent could not complete: no reply, defer for retry. </summary>
    public static AgentOutcome NotCompleted { get; } = new() { Decision = AgentDecision.Silent, Completed = false };
}
