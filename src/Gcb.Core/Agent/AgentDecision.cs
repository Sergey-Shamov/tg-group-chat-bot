using System.Text.Json;
using System.Text.Json.Serialization;

namespace Gcb.Core.Agent;

/// <summary> The agent's decision for a turn: whether to reply, and the reply text when it does. </summary>
public sealed record AgentDecision
{
    /// <summary> Whether the bot replies this turn. </summary>
    [JsonPropertyName("reply")]
    public bool Reply { get; init; }

    /// <summary> The reply text when <see cref="Reply"/> is true; otherwise absent. </summary>
    [JsonPropertyName("text")]
    public string? Text { get; init; }

    /// <summary> The decision to stay silent, used as the safe fallback for missing or malformed output. </summary>
    public static AgentDecision Silent { get; } = new() { Reply = false, Text = null };

    /// <summary>
    ///     Parses the model's raw output into a decision, degrading to <see cref="Silent"/> when the output is
    ///     missing, is not the expected JSON shape, or asks to reply without text. Never throws.
    /// </summary>
    public static AgentDecision Parse(string? rawOutput)
    {
        if (string.IsNullOrWhiteSpace(rawOutput))
            return Silent;

        AgentDecision? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize<AgentDecision>(rawOutput);
        }
        catch (JsonException)
        {
            return Silent;
        }

        // A reply with no usable text is treated as silence — there is nothing to send.
        if (parsed is null || !parsed.Reply || string.IsNullOrWhiteSpace(parsed.Text))
            return Silent;

        return parsed;
    }
}
