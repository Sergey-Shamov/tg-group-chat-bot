using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.Agents.AI;

namespace Gcb.Core.Agent;

/// <summary> A <see cref="ChatSession"/> backed by a framework <see cref="AgentSession"/>. </summary>
[ExcludeFromCodeCoverage] // Thin adapter over the framework session; turn logic is covered via the IChatParticipant fake.
internal sealed class FrameworkChatSession(AgentSession session) : ChatSession
{
    /// <summary> The wrapped framework session. </summary>
    public AgentSession Session { get; } = session;
}

/// <summary>
///     The production <see cref="IChatParticipant"/>: adapts a framework <see cref="AIAgent"/> to the narrow seam
///     <see cref="ChatAgent"/> drives, mapping sessions to and from <see cref="AgentSession"/> and running a turn
///     as a single-shot agent call whose reply text is the model's raw decision output.
/// </summary>
[ExcludeFromCodeCoverage] // Thin adapter over AIAgent; the orchestration that uses it is covered via the fake.
public sealed class ChatParticipant(AIAgent agent) : IChatParticipant
{
    /// <inheritdoc />
    public async Task<ChatSession> CreateSessionAsync(CancellationToken cancellationToken) =>
        new FrameworkChatSession(await agent.CreateSessionAsync(cancellationToken));

    /// <inheritdoc />
    public async Task<ChatSession> RestoreSessionAsync(JsonElement serialized, CancellationToken cancellationToken) =>
        new FrameworkChatSession(await agent.DeserializeSessionAsync(serialized, cancellationToken: cancellationToken));

    /// <inheritdoc />
    public async Task<string?> RunAsync(ChatSession session, string userMessage, CancellationToken cancellationToken)
    {
        var response = await agent.RunAsync(userMessage, Unwrap(session), cancellationToken: cancellationToken);
        return response.Text;
    }

    /// <inheritdoc />
    public async Task<JsonElement> SerializeSessionAsync(ChatSession session, CancellationToken cancellationToken) =>
        await agent.SerializeSessionAsync(Unwrap(session), cancellationToken: cancellationToken);

    private static AgentSession Unwrap(ChatSession session) =>
        ((FrameworkChatSession)session).Session;
}
