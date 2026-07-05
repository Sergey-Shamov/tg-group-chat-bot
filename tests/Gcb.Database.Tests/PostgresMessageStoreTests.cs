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
        await dbContext.ChatLocks.ExecuteDeleteAsync();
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
                var store = new PostgresMessageStore(dbContext, _time);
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

    private async Task AppendAsync(long chatId, int updateId, string? text = null, TimeProvider? time = null)
    {
        await using var dbContext = fixture.CreateContext();
        var store = new PostgresMessageStore(dbContext, time ?? _time);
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

    private async Task<ClaimedBatch?> ClaimAsync()
    {
        await using var dbContext = fixture.CreateContext();
        var store = new PostgresMessageStore(dbContext, _time);
        return await store.ClaimAsync(CancellationToken.None);
    }

    private async Task CompleteAsync(ClaimedBatch batch)
    {
        await using var dbContext = fixture.CreateContext();
        var store = new PostgresMessageStore(dbContext, _time);
        await store.CompleteAsync(batch, CancellationToken.None);
    }
}
