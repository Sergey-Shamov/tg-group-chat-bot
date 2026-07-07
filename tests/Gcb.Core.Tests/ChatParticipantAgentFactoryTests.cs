using Gcb.Core.Agent;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace Gcb.Core.Tests;

/// <summary> The factory builds the agent's options with its instructions, decision schema, and compaction reducer. </summary>
public sealed class ChatParticipantAgentFactoryTests
{
    private static ChatParticipantAgentFactory Factory() =>
        new(
            new ProviderClientBuilder(new ProviderCredentials { GroqApiKey = "g", OpenRouterApiKey = "o" }),
            new ChatParticipantAgentSettings
            {
                Model = AgentModel.OpenRouter_DeepSeek_V4_Flash,
                SummarizerModel = AgentModel.Groq_Llama_3_1_8b_Instant,
                CompactionMessageThreshold = 40,
            });

    [Fact]
    public void BuildOptions_carries_the_agent_instructions()
    {
        var options = Factory().BuildOptions();

        Assert.Equal(AgentInstructions.System, options.ChatOptions?.Instructions);
        Assert.Equal(ChatParticipantAgentFactory.AgentName, options.Name);
    }

    [Fact]
    public void BuildOptions_sets_the_strict_decision_schema()
    {
        var options = Factory().BuildOptions();

        var format = Assert.IsType<ChatResponseFormatJson>(options.ChatOptions?.ResponseFormat);
        Assert.Equal("chat_decision", format.SchemaName);
        // The schema is derived from AgentDecision, so it constrains the reply flag.
        Assert.NotNull(format.Schema);
        Assert.Contains("reply", format.Schema.ToString());
    }

    [Fact]
    public void BuildOptions_attaches_a_compaction_history_provider()
    {
        var options = Factory().BuildOptions();

        var provider = Assert.IsType<InMemoryChatHistoryProvider>(options.ChatHistoryProvider);
        Assert.NotNull(provider.ChatReducer);
    }
}
