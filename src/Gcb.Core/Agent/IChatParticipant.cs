using System.Text.Json;
using Microsoft.Agents.AI;

namespace Gcb.Core.Agent;

/// <summary>
///     A conversation session the agent runs a turn on, carried across turns. Wraps the framework's session so
///     the turn orchestration in <see cref="ChatAgent"/> stays independent of the agent framework and testable.
/// </summary>
public abstract class ChatSession;

/// <summary>
///     The narrow seam <see cref="ChatAgent"/> drives: create or restore a session, run one turn on it returning
///     the model's raw decision text, and serialize the session back to JSON. Implemented over a framework
///     <see cref="AIAgent"/>; faked in tests so the turn logic is exercised without a live model.
/// </summary>
public interface IChatParticipant
{
    /// <summary> Creates a fresh session with no prior history. </summary>
    Task<ChatSession> CreateSessionAsync(CancellationToken cancellationToken);

    /// <summary> Restores a session from previously serialized state. </summary>
    Task<ChatSession> RestoreSessionAsync(JsonElement serialized, CancellationToken cancellationToken);

    /// <summary> Runs one turn on the session with the given user message, returning the model's raw decision text. </summary>
    Task<string?> RunAsync(ChatSession session, string userMessage, CancellationToken cancellationToken);

    /// <summary> Serializes the session's current state for persistence. </summary>
    Task<JsonElement> SerializeSessionAsync(ChatSession session, CancellationToken cancellationToken);
}
