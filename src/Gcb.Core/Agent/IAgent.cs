using Gcb.Core.Updates;

namespace Gcb.Core.Agent;

/// <summary>
///     Considers a chat's claimed updates and reports the turn's outcome: whether the bot replies, the reply to
///     record, and whether the turn completed. The agent does not enqueue the reply or complete the claim — it
///     reports the outcome and the processing stage performs those side effects.
/// </summary>
public interface IAgent
{
    /// <summary> Considers the batch's updates against the chat's ongoing context and reports the turn's outcome. </summary>
    Task<AgentOutcome> ConsiderAsync(ClaimedBatch batch, IReadOnlyList<ChatUpdate> history, CancellationToken cancellationToken);
}
