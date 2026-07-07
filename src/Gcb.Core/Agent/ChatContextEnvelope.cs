using System.Text.Json;
using System.Text.Json.Serialization;

namespace Gcb.Core.Agent;

/// <summary>
///     The stored ongoing context for a chat: the serialized agent session, tagged with the model that produced
///     it. A session is valid only under the model that created it, so a turn restores it only when the tag
///     matches the configured model.
/// </summary>
public sealed record ChatContextEnvelope
{
    /// <summary> The id of the model that produced the session, checked against the configured model on restore. </summary>
    [JsonPropertyName("modelId")]
    public required string ModelId { get; init; }

    /// <summary> The serialized agent session state. </summary>
    [JsonPropertyName("session")]
    public required JsonElement Session { get; init; }

    /// <summary> Serializes the envelope to the string stored as the chat's context. </summary>
    public string Serialize() => JsonSerializer.Serialize(this);

    /// <summary> Parses a stored context string into an envelope, or null when it is absent or unreadable. </summary>
    public static ChatContextEnvelope? TryParse(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored))
            return null;

        try
        {
            return JsonSerializer.Deserialize<ChatContextEnvelope>(stored);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
