using Gcb.Core.History;
using Gcb.Core.Updates;
using Gcb.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace Gcb.Database.Tests;

/// <summary> Store behaviour against real PostgreSQL: persistence, oldest-first claiming, exclusivity, and completion. </summary>
public sealed class PostgresMessageStoreTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private readonly TimeProvider _time = TimeProvider.System;

    public async Task InitializeAsync()
    {
        // Each test starts from empty tables on the shared container.
        await using var dbContext = fixture.CreateContext();
        await dbContext.ChatUpdates.ExecuteDeleteAsync();
        await dbContext.ChatRegistry.ExecuteDeleteAsync();
        await dbContext.ChatHistory.ExecuteDeleteAsync();
        await dbContext.ChatContext.ExecuteDeleteAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task AppendAsync_persists_update_available_to_a_later_claim()
    {
        await AppendAsync(chatId: 1, updateId: 100, text: "hello");

        var batch = await ClaimAsync();

        Assert.NotNull(batch);
        Assert.Equal(1, batch.ChatId);
        var only = Assert.Single(batch.Updates);
        Assert.Equal("hello", only.Update.Text);
        Assert.Equal(100, only.Update.UpdateId);
    }

    [Fact]
    public async Task ClaimAsync_returns_the_chat_with_the_oldest_pending_update()
    {
        // Chat 2's update is stamped earlier, so chat 2 must be claimed before chat 1.
        var earlier = new FakeTimeProvider(DateTimeOffset.UnixEpoch);
        var later = new FakeTimeProvider(DateTimeOffset.UnixEpoch.AddMinutes(1));
        await AppendAsync(chatId: 2, updateId: 1, time: earlier);
        await AppendAsync(chatId: 1, updateId: 2, time: later);

        var batch = await ClaimAsync();

        Assert.NotNull(batch);
        Assert.Equal(2, batch.ChatId);
    }

    [Fact]
    public async Task ClaimAsync_does_not_return_an_already_claimed_chat()
    {
        await AppendAsync(chatId: 1, updateId: 1);
        await AppendAsync(chatId: 2, updateId: 2);

        var first = await ClaimAsync();
        var second = await ClaimAsync();

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.NotEqual(first.ChatId, second.ChatId);
    }

    [Fact]
    public async Task ClaimAsync_returns_null_when_every_chat_with_updates_is_claimed()
    {
        await AppendAsync(chatId: 1, updateId: 1);

        var first = await ClaimAsync();
        var second = await ClaimAsync();

        Assert.NotNull(first);
        Assert.Null(second);
    }

    [Fact]
    public async Task Concurrent_claims_never_hand_the_same_chat_to_two_workers()
    {
        // One chat with updates; many workers claim at once. Exactly one may win it.
        await AppendAsync(chatId: 1, updateId: 1);

        var claims = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(_ => Task.Run(async () =>
            {
                await using var dbContext = fixture.CreateContext();
                var store = StoreFactory.Create(dbContext, _time);
                return await store.ClaimAsync(CancellationToken.None);
            })));

        Assert.Equal(1, claims.Count(batch => batch is not null));
    }

    [Fact]
    public async Task CompleteAsync_removes_the_batch_preserves_later_arrivals_and_releases_the_chat()
    {
        await AppendAsync(chatId: 1, updateId: 1, text: "first");

        var batch = await ClaimAsync();
        Assert.NotNull(batch);

        // An update arrives for the claimed chat while work is in progress.
        await AppendAsync(chatId: 1, updateId: 2, text: "arrived-during-work");

        await CompleteAsync(batch);

        // The chat is released and only the mid-work arrival remains.
        var next = await ClaimAsync();
        Assert.NotNull(next);
        Assert.Equal(1, next.ChatId);
        var only = Assert.Single(next.Updates);
        Assert.Equal("arrived-during-work", only.Update.Text);
    }

    [Fact]
    public async Task Deferred_chat_is_not_claimed_until_its_instant_passes()
    {
        var start = new FakeTimeProvider(DateTimeOffset.UnixEpoch);
        await AppendAsync(chatId: 1, updateId: 1, time: start);

        var batch = await ClaimAsync(start);
        Assert.NotNull(batch);

        var delayedUntil = start.GetUtcNow().AddSeconds(10);
        await DeferAsync(batch.ChatId, delayedUntil, start);

        // Before the deferral elapses: not claimable.
        Assert.Null(await ClaimAsync(start));

        // After it elapses: claimable again.
        start.SetUtcNow(delayedUntil);
        Assert.NotNull(await ClaimAsync(start));
    }

    [Fact]
    public async Task Append_clears_a_deferral_making_the_chat_claimable_at_once()
    {
        var now = new FakeTimeProvider(DateTimeOffset.UnixEpoch);
        await AppendAsync(chatId: 1, updateId: 1, time: now);

        var batch = await ClaimAsync(now);
        Assert.NotNull(batch);
        await DeferAsync(batch.ChatId, now.GetUtcNow().AddMinutes(1), now);
        Assert.Null(await ClaimAsync(now));

        // A new update for the deferred chat clears the deferral.
        await AppendAsync(chatId: 1, updateId: 2, time: now);

        Assert.NotNull(await ClaimAsync(now));
    }

    [Fact]
    public async Task Defer_keeps_the_pending_updates()
    {
        var now = new FakeTimeProvider(DateTimeOffset.UnixEpoch);
        await AppendAsync(chatId: 1, updateId: 1, text: "kept", time: now);

        var batch = await ClaimAsync(now);
        Assert.NotNull(batch);
        var delayedUntil = now.GetUtcNow().AddSeconds(10);
        await DeferAsync(batch.ChatId, delayedUntil, now);

        // After the deferral elapses, the same updates are still there to claim.
        now.SetUtcNow(delayedUntil);
        var next = await ClaimAsync(now);
        Assert.NotNull(next);
        var only = Assert.Single(next.Updates);
        Assert.Equal("kept", only.Update.Text);
    }

    [Fact]
    public async Task A_lock_older_than_the_lease_is_re_claimable_while_a_fresh_one_is_not()
    {
        var lease = TimeSpan.FromSeconds(30);
        var start = new FakeTimeProvider(DateTimeOffset.UnixEpoch);
        await AppendAsync(chatId: 1, updateId: 1, time: start);

        // First claim holds the lock.
        var first = await ClaimAsync(start, lease);
        Assert.NotNull(first);

        // Within the lease: the chat is still exclusive.
        start.SetUtcNow(DateTimeOffset.UnixEpoch.AddSeconds(29));
        Assert.Null(await ClaimAsync(start, lease));

        // Past the lease: the stale lock no longer excludes the chat.
        start.SetUtcNow(DateTimeOffset.UnixEpoch.AddSeconds(31));
        Assert.NotNull(await ClaimAsync(start, lease));
    }

    [Fact]
    public async Task CompleteAsync_records_a_history_entry_with_the_turns_member_messages()
    {
        await AppendAsync(chatId: 1, updateId: 1, text: "first");
        await AppendAsync(chatId: 1, updateId: 2, text: "second");

        var batch = await ClaimAsync();
        Assert.NotNull(batch);
        await CompleteAsync(batch);

        await using var dbContext = fixture.CreateContext();
        var entry = await dbContext.ChatHistory.AsNoTracking().SingleAsync(row => row.ChatId == 1);
        Assert.Equal(2, entry.Messages.Count);
        Assert.All(entry.Messages, m => Assert.Equal(MessageSender.Member, m.Sender));
        Assert.Equal(["first", "second"], entry.Messages.Select(m => m.Text));
    }

    [Fact]
    public async Task CompleteAsync_history_entry_survives_removal_of_the_updates()
    {
        await AppendAsync(chatId: 1, updateId: 1, text: "kept in history");

        var batch = await ClaimAsync();
        Assert.NotNull(batch);
        await CompleteAsync(batch);

        await using var dbContext = fixture.CreateContext();
        // Updates are gone…
        Assert.False(await dbContext.ChatUpdates.AnyAsync(row => row.ChatId == 1));
        // …but the history entry remains.
        Assert.True(await dbContext.ChatHistory.AnyAsync(row => row.ChatId == 1));
    }

    [Fact]
    public async Task CompleteAsync_appends_the_bot_reply_to_the_history_entry()
    {
        await AppendAsync(chatId: 1, updateId: 1, text: "member says hi");

        var batch = await ClaimAsync();
        Assert.NotNull(batch);
        var reply = new ChatHistoryMessage
        {
            Sender = MessageSender.Bot,
            SenderUsername = "the_bot",
            Text = "bot says hi back",
            Timestamp = DateTimeOffset.UnixEpoch,
        };

        await using (var dbContext = fixture.CreateContext())
        {
            var store = StoreFactory.Create(dbContext, _time);
            await store.CompleteAsync(batch, reply, CancellationToken.None);
        }

        await using var readContext = fixture.CreateContext();
        var entry = await readContext.ChatHistory.AsNoTracking().SingleAsync(row => row.ChatId == 1);
        Assert.Equal(2, entry.Messages.Count);
        Assert.Equal(MessageSender.Member, entry.Messages[0].Sender);
        Assert.Equal(MessageSender.Bot, entry.Messages[1].Sender);
        Assert.Equal("bot says hi back", entry.Messages[1].Text);
    }

    private async Task AppendAsync(long chatId, int updateId, string? text = null, TimeProvider? time = null)
    {
        await using var dbContext = fixture.CreateContext();
        var store = StoreFactory.Create(dbContext, time ?? _time);
        await store.AppendAsync(
            new ChatUpdate
            {
                UpdateId = updateId,
                ChatId = chatId,
                Kind = text is null ? ChatUpdateKind.Other : ChatUpdateKind.TextMessage,
                Text = text,
            },
            CancellationToken.None);
    }

    private async Task<ClaimedBatch?> ClaimAsync(TimeProvider? time = null, TimeSpan? lease = null)
    {
        await using var dbContext = fixture.CreateContext();
        var store = StoreFactory.Create(dbContext, time ?? _time, lease);
        return await store.ClaimAsync(CancellationToken.None);
    }

    private async Task CompleteAsync(ClaimedBatch batch)
    {
        await using var dbContext = fixture.CreateContext();
        var store = StoreFactory.Create(dbContext, _time);
        await store.CompleteAsync(batch, botReply: null, CancellationToken.None);
    }

    private async Task DeferAsync(long chatId, DateTimeOffset delayedUntil, TimeProvider time)
    {
        await using var dbContext = fixture.CreateContext();
        var store = StoreFactory.Create(dbContext, time);
        await store.DeferAsync(chatId, delayedUntil, CancellationToken.None);
    }
}
