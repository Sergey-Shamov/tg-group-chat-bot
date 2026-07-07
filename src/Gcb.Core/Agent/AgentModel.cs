namespace Gcb.Core.Agent;

/// <summary> The LLM providers a model can run on; selects the endpoint and API key the client is built against. </summary>
public enum Provider
{
    /// <summary> Groq's OpenAI-compatible API. </summary>
    Groq,

    /// <summary> OpenRouter's OpenAI-compatible API. </summary>
    OpenRouter,
}

/// <summary>
///     The models the agent can run on, named provider-first. Configuration carries these enum names;
///     <see cref="AgentModelExtensions"/> maps each to the provider it runs on and the model id its API expects.
/// </summary>
public enum AgentModel
{
    /// <summary> Groq-hosted Llama 3.3 70B Versatile. </summary>
    Groq_Llama_3_3_70b_Versatile,

    /// <summary> Groq-hosted OpenAI GPT-OSS 120B. </summary>
    Groq_Gpt_Oss_120b,

    /// <summary> Groq-hosted Llama 3.1 8B Instant, small and fast — suited to summarizing context. </summary>
    Groq_Llama_3_1_8b_Instant,

    /// <summary> OpenRouter-hosted DeepSeek V4 Flash. </summary>
    OpenRouter_DeepSeek_V4_Flash,
}

/// <summary> Maps <see cref="AgentModel"/> values to their provider and the model id the provider's API expects. </summary>
public static class AgentModelExtensions
{
    /// <summary> The provider this model runs on, selecting the endpoint and credential the client uses. </summary>
    public static Provider ToProvider(this AgentModel model) => model switch
    {
        AgentModel.Groq_Llama_3_3_70b_Versatile => Provider.Groq,
        AgentModel.Groq_Gpt_Oss_120b => Provider.Groq,
        AgentModel.Groq_Llama_3_1_8b_Instant => Provider.Groq,
        AgentModel.OpenRouter_DeepSeek_V4_Flash => Provider.OpenRouter,
        _ => throw new ArgumentOutOfRangeException(nameof(model), model, "Unknown agent model."),
    };

    /// <summary> The model id the provider's API expects for this model. </summary>
    public static string ToModelId(this AgentModel model) => model switch
    {
        AgentModel.Groq_Llama_3_3_70b_Versatile => "llama-3.3-70b-versatile",
        AgentModel.Groq_Gpt_Oss_120b => "openai/gpt-oss-120b",
        AgentModel.Groq_Llama_3_1_8b_Instant => "llama-3.1-8b-instant",
        AgentModel.OpenRouter_DeepSeek_V4_Flash => "deepseek/deepseek-v4-flash",
        _ => throw new ArgumentOutOfRangeException(nameof(model), model, "Unknown agent model."),
    };
}
