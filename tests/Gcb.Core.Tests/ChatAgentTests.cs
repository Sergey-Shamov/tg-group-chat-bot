using System.ClientModel;
using System.Text.Json;
using Gcb.Core.Agent;
using Gcb.Core.History;
using Gcb.Core.Tests.Fakes;
using Gcb.Core.Updates;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

namespace Gcb.Core.Tests;

/// <summary> The agent turn: session round-trip, decision parsing, persistence, and outcome reporting. </summary>
public sealed class ChatAgentTests
{
    private const AgentModel Model = AgentModel.OpenRouter_DeepSeek_V4_Flash;
    private static readonly IReadOnlyList<ChatUpdate> NoHistory = [];

    [Fact]
    public async Task Reply_decision_enqueues_text_and_records_the_bot_reply()
    {
        var participant = new FakeChatParticipant { NextDecision = """{"reply": true, "text": "lol same"}""" };
        var agent = Agent(participant, new FakeChatContextStore(), out _);

        var outcome = await agent.ConsiderAsync(Batch(42), NoHistory, CancellationToken.None);

        Assert.True(outcome.Completed);
        Assert.True(outcome.Decision.Reply);
        Assert.Equal("lol same", outcome.Decision.Text);
        Assert.NotNull(outcome.BotReply);
        Assert.Equal(MessageSender.Bot, outcome.BotReply!.Sender);
        Assert.Equal("lol same", outcome.BotReply.Text);
    }

    [Fact]
    public async Task Silent_decision_records_no_reply()
    {
        var participant = new FakeChatParticipant { NextDecision = """{"reply": false, "text": null}""" };
        var agent = Agent(participant, new FakeChatContextStore(), out _);

        var outcome = await agent.ConsiderAsync(Batch(42), NoHistory, CancellationToken.None);

        Assert.True(outcome.Completed);
        Assert.False(outcome.Decision.Reply);
        Assert.Null(outcome.BotReply);
    }

    [Fact]
    public async Task Malformed_output_degrades_to_silent()
    {
        var participant = new FakeChatParticipant { NextDecision = "not json" };
        var agent = Agent(participant, new FakeChatContextStore(), out _);

        var outcome = await agent.ConsiderAsync(Batch(42), NoHistory, CancellationToken.None);

        Assert.True(outcome.Completed);
        Assert.False(outcome.Decision.Reply);
        Assert.Null(outcome.BotReply);
    }

    [Fact]
    public async Task An_all_non_text_batch_is_not_sent_to_the_model()
    {
        var participant = new FakeChatParticipant();
        var agent = Agent(participant, new FakeChatContextStore(), out _);

        var outcome = await agent.ConsiderAsync(NonTextBatch(42), NoHistory, CancellationToken.None);

        Assert.True(outcome.Completed);
        Assert.False(outcome.Decision.Reply);
        Assert.Equal(0, participant.RunCount);
    }

    [Fact]
    public async Task Session_persists_across_turns_and_carries_the_bot_reply()
    {
        var store = new FakeChatContextStore();

        // Turn 1: the bot replies, so its own reply is written into the persisted session.
        var first = new FakeChatParticipant { NextDecision = """{"reply": true, "text": "hi all"}""" };
        await Agent(first, store, out _).ConsiderAsync(Batch(42, "hello"), NoHistory, CancellationToken.None);

        // Turn 2: a fresh participant restores the stored session; it must see turn 1's lines, including the bot's reply.
        var second = new FakeChatParticipant();
        await Agent(second, store, out _).ConsiderAsync(Batch(42, "still there?"), NoHistory, CancellationToken.None);

        // The second run restored the prior session rather than starting empty (RunAsync appended to restored lines).
        var restored = Assert.IsType<FakeChatParticipant.FakeSession>(await RestoreLatest(second, store, 42));
        Assert.Contains("bot:hi all", restored.Lines);
        Assert.Contains(restored.Lines, line => line.Contains("hello"));
    }

    [Fact]
    public async Task Model_mismatch_starts_a_fresh_session_and_warns()
    {
        var store = new FakeChatContextStore();
        // Stored context tagged with a different model than the configured one.
        store.Seed(42, """{"modelId":"some-other-model","session":["user:old"]}""");
        var participant = new FakeChatParticipant();
        var agent = Agent(participant, store, out var logger);

        await agent.ConsiderAsync(Batch(42, "hi"), NoHistory, CancellationToken.None);

        // The stored "user:old" line was not restored — the run started from a fresh session.
        Assert.DoesNotContain(participant.RunInputs, input => input.Contains("old"));
        Assert.Contains(logger.Collector.GetSnapshot(), record =>
            record.Level == LogLevel.Warning && record.Message.Contains("fresh session"));
    }

    [Fact]
    public async Task Provider_failure_reports_not_completed_without_persisting_or_replying()
    {
        var store = new FakeChatContextStore();
        var participant = new FakeChatParticipant { RunThrows = new ClientResultException("boom", response: null!) };
        var agent = Agent(participant, store, out _);

        var outcome = await agent.ConsiderAsync(Batch(42, "hi"), NoHistory, CancellationToken.None);

        Assert.False(outcome.Completed);
        Assert.False(outcome.Decision.Reply);
        Assert.Null(outcome.BotReply);
        Assert.Equal(0, store.WriteCount); // No partial session persisted.
    }

    [Fact]
    public async Task Over_threshold_session_is_compacted_before_it_is_written()
    {
        // The compaction reducer runs inside the real agent's RunAsync; at the ChatAgent level we assert that a
        // participant which compacts its session on run yields a shorter persisted session than it received.
        var store = new FakeChatContextStore();
        store.Seed(42, """{"modelId":"deepseek/deepseek-v4-flash","session":["a","b","c","d","e","f"]}""");
        var participant = new CompactingParticipant(keepLast: 2);
        var agent = Agent(participant, store, out _);

        await agent.ConsiderAsync(Batch(42, "hi"), NoHistory, CancellationToken.None);

        var persisted = await store.ReadAsync(42, CancellationToken.None);
        var envelope = ChatContextEnvelope.TryParse(persisted);
        Assert.NotNull(envelope);
        var lines = envelope!.Session.Deserialize<List<string>>()!;
        Assert.True(lines.Count <= 3, $"Expected the session compacted to <= 3 lines, got {lines.Count}.");
    }

    private static ChatAgent Agent(IChatParticipant participant, FakeChatContextStore store, out FakeLogger<ChatAgent> logger)
    {
        logger = new FakeLogger<ChatAgent>();
        return new ChatAgent(participant, store, Model, TimeSpan.FromSeconds(30), logger);
    }

    private static async Task<ChatSession> RestoreLatest(IChatParticipant participant, FakeChatContextStore store, long chatId)
    {
        var envelope = ChatContextEnvelope.TryParse(await store.ReadAsync(chatId, CancellationToken.None));
        return await participant.RestoreSessionAsync(envelope!.Session, CancellationToken.None);
    }

    private static ClaimedBatch Batch(long chatId, string text = "hi") =>
        new()
        {
            ChatId = chatId,
            ClaimedAt = DateTimeOffset.UnixEpoch,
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
                        SenderUsername = "alice",
                        Text = text,
                        MessageTimestamp = DateTimeOffset.UnixEpoch,
                    },
                },
            ],
        };

    private static ClaimedBatch NonTextBatch(long chatId) =>
        new()
        {
            ChatId = chatId,
            ClaimedAt = DateTimeOffset.UnixEpoch,
            Updates =
            [
                new ClaimedUpdate
                {
                    RowId = 1,
                    Update = new ChatUpdate { UpdateId = 1, ChatId = chatId, Kind = ChatUpdateKind.Other },
                },
            ],
        };

    /// <summary> A participant whose run compacts its restored session down to the most recent lines before persisting. </summary>
    private sealed class CompactingParticipant(int keepLast) : IChatParticipant
    {
        private List<string> _lines = [];

        public Task<ChatSession> CreateSessionAsync(CancellationToken cancellationToken)
        {
            _lines = [];
            return Task.FromResult<ChatSession>(new FakeChatParticipant.FakeSession());
        }

        public Task<ChatSession> RestoreSessionAsync(System.Text.Json.JsonElement serialized, CancellationToken cancellationToken)
        {
            _lines = serialized.Deserialize<List<string>>() ?? [];
            return Task.FromResult<ChatSession>(new FakeChatParticipant.FakeSession { Lines = _lines });
        }

        public Task<string?> RunAsync(ChatSession session, string userMessage, CancellationToken cancellationToken)
        {
            _lines.Add($"user:{userMessage}");
            if (_lines.Count > keepLast)
                _lines = _lines.TakeLast(keepLast).ToList(); // Simulate the reducer compacting older turns.
            return Task.FromResult<string?>("""{"reply": false, "text": null}""");
        }

        public Task<System.Text.Json.JsonElement> SerializeSessionAsync(ChatSession session, CancellationToken cancellationToken) =>
            Task.FromResult(System.Text.Json.JsonSerializer.SerializeToElement(_lines));
    }
}
