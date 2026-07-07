using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Compaction;
using Microsoft.Extensions.AI;

namespace Gcb.Core.Agent;

/// <summary> The settings that shape the chat participant agent: its model, its summarizer model, and when to compact. </summary>
public sealed record ChatParticipantAgentSettings
{
    /// <summary> The model the agent runs on. </summary>
    public required AgentModel Model { get; init; }

    /// <summary> The small, fast model that summarizes older turns when the session is compacted. </summary>
    public required AgentModel SummarizerModel { get; init; }

    /// <summary> The message count above which the session is compacted before it is saved. </summary>
    public required int CompactionMessageThreshold { get; init; }

    /// <summary> The most-recent message groups kept verbatim when compacting; older groups are summarized. </summary>
    public int PreservedGroups { get; init; } = 2;
}

/// <summary>
///     Builds the chat participant agent: a Responses-backed <see cref="AIAgent"/> carrying this agent's
///     instructions, its strict-JSON <see cref="AgentDecision"/> response schema, and a client-side history
///     provider that summarizes older turns once the session grows past the configured threshold. This is the
///     agent's own creation unit; provider plumbing is resolved through the shared <see cref="ProviderClientBuilder"/>.
/// </summary>
public sealed class ChatParticipantAgentFactory(ProviderClientBuilder clientBuilder, ChatParticipantAgentSettings settings)
{
    /// <summary> The agent's name, surfaced in framework diagnostics. </summary>
    public const string AgentName = "ChatParticipant";

    /// <summary> Builds the agent's options: instructions, the decision schema, and the compaction history provider. </summary>
    public ChatClientAgentOptions BuildOptions()
    {
        var summarizerClient = clientBuilder.BuildResponsesClient(settings.SummarizerModel);
#pragma warning disable MAAI001 // The Agent Framework compaction APIs are experimental in Microsoft.Agents.AI 1.12.0.
        var summarization = new SummarizationCompactionStrategy(
            summarizerClient,
            CompactionTriggers.MessagesExceed(settings.CompactionMessageThreshold),
            minimumPreservedGroups: settings.PreservedGroups);
        var chatReducer = summarization.AsChatReducer();
#pragma warning restore MAAI001

        var historyProvider = new InMemoryChatHistoryProvider(new InMemoryChatHistoryProviderOptions
        {
            ChatReducer = chatReducer,
            ReducerTriggerEvent = InMemoryChatHistoryProviderOptions.ChatReducerTriggerEvent.AfterMessageAdded,
        });

        return new ChatClientAgentOptions
        {
            Name = AgentName,
            ChatOptions = new ChatOptions
            {
                Instructions = AgentInstructions.System,
                ResponseFormat = ChatResponseFormat.ForJsonSchema<AgentDecision>(
                    JsonSerializerOptions.Default,
                    schemaName: "chat_decision",
                    schemaDescription: "Whether the bot replies this turn, and the reply text when it does."),
            },
            ChatHistoryProvider = historyProvider,
        };
    }

    /// <summary> Creates the agent over its model's Responses client and the built options. </summary>
    [ExcludeFromCodeCoverage] // Thin SDK construction; the options it depends on are covered via BuildOptions.
    public AIAgent Create() =>
        clientBuilder.BuildResponsesClient(settings.Model).AsAIAgent(BuildOptions());
}
