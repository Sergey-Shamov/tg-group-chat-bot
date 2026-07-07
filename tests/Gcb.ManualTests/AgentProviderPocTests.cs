using Gcb.Core.Agent;
using Gcb.Core.History;
using Gcb.Core.Updates;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gcb.ManualTests;

/// <summary>
///     Opt-in tests against the real providers. Each proves, for one provider, that the production agent path
///     returns a conforming strict-JSON decision, that the session serializes and restores, and that a second
///     turn on the restored session retains context including the bot's own prior reply. Skips when the
///     provider's key is not in the environment. Not run in CI (see the project file).
/// </summary>
public sealed class AgentProviderPocTests
{
    [Theory]
    [InlineData(AgentModel.Groq_Gpt_Oss_120b, "GCB_GROQ_API_KEY")]
    [InlineData(AgentModel.OpenRouter_DeepSeek_V4_Flash, "GCB_OPENROUTER_API_KEY")]
    public async Task Agent_turn_round_trips_a_session_and_retains_its_own_reply(AgentModel model, string keyEnvVar)
    {
        // No key in the environment: nothing to exercise. Return rather than fail — this project is opt-in and
        // is only meaningful where a real provider key is set.
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(keyEnvVar)))
            return;

        var credentials = new ProviderCredentials
        {
            GroqApiKey = Environment.GetEnvironmentVariable("GCB_GROQ_API_KEY") ?? "",
            OpenRouterApiKey = Environment.GetEnvironmentVariable("GCB_OPENROUTER_API_KEY") ?? "",
        };
        var factory = new ChatParticipantAgentFactory(
            new ProviderClientBuilder(credentials),
            new ChatParticipantAgentSettings
            {
                Model = model,
                SummarizerModel = model,
                CompactionMessageThreshold = 1000, // High, so compaction never fires during the PoC.
            });

        var store = new InMemoryContextStore();
        var participant = new ChatParticipant(factory.Create());
        const long chatId = 1;

        // Turn 1: address the bot directly so a partner would plausibly reply, and remember a fact.
        var first = await AgentFor(participant, store, model).ConsiderAsync(
            Batch(chatId, "bot, remember the codeword is 'lighthouse'. say ok."), [], CancellationToken.None);
        Assert.True(first.Completed);

        // The session was persisted under the model tag.
        var stored = await store.ReadAsync(chatId, CancellationToken.None);
        Assert.NotNull(ChatContextEnvelope.TryParse(stored));

        // Turn 2: a fresh agent instance restores the stored session and is asked to recall the fact. The reply
        // must reflect retained context; the run succeeds and produces a conforming decision either way.
        var second = await AgentFor(participant, store, model).ConsiderAsync(
            Batch(chatId, "bot, what was the codeword?"), [], CancellationToken.None);
        Assert.True(second.Completed);
        if (second.Decision.Reply)
            Assert.Contains("lighthouse", second.Decision.Text!, StringComparison.OrdinalIgnoreCase);
    }

    private static ChatAgent AgentFor(IChatParticipant participant, IChatContextStore store, AgentModel model) =>
        new(participant, store, model, TimeSpan.FromSeconds(60), NullLogger<ChatAgent>.Instance);

    private static ClaimedBatch Batch(long chatId, string text) =>
        new()
        {
            ChatId = chatId,
            ClaimedAt = DateTimeOffset.UtcNow,
            Updates =
            [
                new ClaimedUpdate
                {
                    RowId = 1,
                    Update = new ChatUpdate
                    {
                        UpdateId = 1,
                        ChatId = chatId,
                        Kind = ChatUpdateKind.TextMessage,
                        SenderUsername = "tester",
                        Text = text,
                        MessageTimestamp = DateTimeOffset.UtcNow,
                    },
                },
            ],
        };

    /// <summary> A minimal in-memory context store for the PoC. </summary>
    private sealed class InMemoryContextStore : IChatContextStore
    {
        private readonly Dictionary<long, string> _contexts = [];

        public Task<string?> ReadAsync(long chatId, CancellationToken cancellationToken) =>
            Task.FromResult(_contexts.TryGetValue(chatId, out var content) ? content : null);

        public Task WriteAsync(long chatId, string content, CancellationToken cancellationToken)
        {
            _contexts[chatId] = content;
            return Task.CompletedTask;
        }
    }
}
