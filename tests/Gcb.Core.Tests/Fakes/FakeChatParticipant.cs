using System.Text.Json;
using Gcb.Core.Agent;

namespace Gcb.Core.Tests.Fakes;

/// <summary>
///     An in-memory <see cref="IChatParticipant"/> for testing the agent turn without a live model. It models a
///     session as a list of turn lines (member input and the bot's own replies), so serialize/restore round-trips
///     the conversation and a restored session carries the bot's prior replies — the property the real framework
///     session guarantees. The decision it returns and an optional failure are configurable per test.
/// </summary>
public sealed class FakeChatParticipant : IChatParticipant
{
    /// <summary> A session as an ordered list of recorded lines. </summary>
    public sealed class FakeSession : ChatSession
    {
        public List<string> Lines { get; init; } = [];
    }

    /// <summary> The raw decision text the model returns each run; a JSON decision by default. </summary>
    public string? NextDecision { get; set; } = """{"reply": false, "text": null}""";

    /// <summary> When set, RunAsync throws this to simulate a provider failure or timeout. </summary>
    public Exception? RunThrows { get; set; }

    /// <summary> How many turns were run. </summary>
    public int RunCount { get; private set; }

    /// <summary> The user messages passed to each run, in order. </summary>
    public List<string> RunInputs { get; } = [];

    public Task<ChatSession> CreateSessionAsync(CancellationToken cancellationToken) =>
        Task.FromResult<ChatSession>(new FakeSession());

    public Task<ChatSession> RestoreSessionAsync(JsonElement serialized, CancellationToken cancellationToken)
    {
        var lines = serialized.Deserialize<List<string>>() ?? [];
        return Task.FromResult<ChatSession>(new FakeSession { Lines = lines });
    }

    public Task<string?> RunAsync(ChatSession session, string userMessage, CancellationToken cancellationToken)
    {
        RunCount++;
        RunInputs.Add(userMessage);
        if (RunThrows is not null)
            throw RunThrows;

        var fake = (FakeSession)session;
        fake.Lines.Add($"user:{userMessage}");
        var decision = AgentDecision.Parse(NextDecision);
        if (decision.Reply)
            fake.Lines.Add($"bot:{decision.Text}"); // The bot's own reply becomes part of the session, as in the real one.

        return Task.FromResult(NextDecision);
    }

    public Task<JsonElement> SerializeSessionAsync(ChatSession session, CancellationToken cancellationToken)
    {
        var fake = (FakeSession)session;
        var element = JsonSerializer.SerializeToElement(fake.Lines);
        return Task.FromResult(element);
    }
}
