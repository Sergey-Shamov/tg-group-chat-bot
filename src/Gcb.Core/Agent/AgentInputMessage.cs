using System.Text.Json;
using System.Text.Json.Serialization;
using Gcb.Core.Updates;

namespace Gcb.Core.Agent;

/// <summary> One chat message handed to the agent as input: who said what, and when. </summary>
public sealed record AgentInputMessage
{
    /// <summary> When the message was sent, so the agent can judge timing and recency. </summary>
    [JsonPropertyName("timestamp")]
    public DateTimeOffset? Timestamp { get; init; }

    /// <summary> The sender's username, so the agent knows who is speaking. </summary>
    [JsonPropertyName("userName")]
    public string? UserName { get; init; }

    /// <summary> The message text the agent reacts to. </summary>
    [JsonPropertyName("text")]
    public string? Text { get; init; }
}

/// <summary> Builds the agent's turn input from a claimed batch's updates. </summary>
public static class AgentInput
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>
    ///     Maps a batch's text updates to agent input messages, in claim order. Non-text updates are excluded.
    ///     TODO: represent non-text updates (member joins/leaves, edits, service messages) to the agent.
    /// </summary>
    public static IReadOnlyList<AgentInputMessage> FromBatch(ClaimedBatch batch) =>
        batch.Updates
            .Select(claimed => claimed.Update)
            .Where(update => update.Kind == ChatUpdateKind.TextMessage)
            .Select(update => new AgentInputMessage
            {
                Timestamp = update.MessageTimestamp,
                UserName = update.SenderUsername,
                Text = update.Text,
            })
            .ToList();

    /// <summary> Serializes the input messages to the JSON array sent to the agent as the turn's user message. </summary>
    public static string Serialize(IReadOnlyList<AgentInputMessage> messages) =>
        JsonSerializer.Serialize(messages, SerializerOptions);
}
