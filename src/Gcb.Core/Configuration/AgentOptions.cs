using System.Diagnostics.CodeAnalysis;
using Gcb.Core.Agent;

namespace Gcb.Core.Configuration;

/// <summary> Configuration for the chat participant agent: its models, provider keys, compaction, and call bound. </summary>
[ExcludeFromCodeCoverage]
public sealed class AgentOptions
{
    /// <summary> Configuration section name these options bind to. </summary>
    public const string SectionName = "Agent";

    /// <summary> The model the agent runs on. </summary>
    public AgentModel Model { get; init; } = AgentModel.OpenRouter_DeepSeek_V4_Flash;

    /// <summary> The small, fast model that summarizes older turns when the session is compacted. </summary>
    public AgentModel SummarizerModel { get; init; } = AgentModel.Groq_Llama_3_1_8b_Instant;

    /// <summary> API key for Groq's OpenAI-compatible endpoint. </summary>
    public string GroqApiKey { get; init; } = string.Empty;

    /// <summary> API key for OpenRouter's OpenAI-compatible endpoint. </summary>
    public string OpenRouterApiKey { get; init; } = string.Empty;

    /// <summary> The session message count above which the session is compacted before it is saved. </summary>
    public int CompactionMessageThreshold { get; init; } = 40;

    /// <summary> The maximum wall-clock time a single agent call may take before it is cancelled. </summary>
    public TimeSpan CallTimeout { get; init; } = TimeSpan.FromSeconds(30);
}
