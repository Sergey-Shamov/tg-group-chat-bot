using Gcb.Database;
using Microsoft.EntityFrameworkCore;

namespace Gcb.Database.Tests;

/// <summary> Outbox store behaviour against real PostgreSQL: enqueue, peek oldest first, and delete. </summary>
public sealed class PostgresOutboxStoreTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private readonly TimeProvider _time = TimeProvider.System;

    public async Task InitializeAsync()
    {
        await using var dbContext = fixture.CreateContext();
        await dbContext.OutboxMessages.ExecuteDeleteAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task PeekOldest_returns_null_when_the_outbox_is_empty()
    {
        await using var dbContext = fixture.CreateContext();
        var store = new PostgresOutboxStore(dbContext, _time);

        Assert.Null(await store.PeekOldestAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Enqueue_then_peek_returns_the_reply()
    {
        await EnqueueAsync(chatId: 42, "hello there");

        await using var dbContext = fixture.CreateContext();
        var message = await new PostgresOutboxStore(dbContext, _time).PeekOldestAsync(CancellationToken.None);

        Assert.NotNull(message);
        Assert.Equal(42, message!.ChatId);
        Assert.Equal("hello there", message.Text);
    }

    [Fact]
    public async Task Peek_returns_the_oldest_reply_first()
    {
        await EnqueueAsync(chatId: 1, "first");
        await EnqueueAsync(chatId: 1, "second");

        await using var dbContext = fixture.CreateContext();
        var message = await new PostgresOutboxStore(dbContext, _time).PeekOldestAsync(CancellationToken.None);

        Assert.Equal("first", message!.Text);
    }

    [Fact]
    public async Task Delete_removes_the_reply_so_the_next_is_peeked()
    {
        await EnqueueAsync(chatId: 1, "first");
        await EnqueueAsync(chatId: 1, "second");

        await using var dbContext = fixture.CreateContext();
        var store = new PostgresOutboxStore(dbContext, _time);
        var first = await store.PeekOldestAsync(CancellationToken.None);
        await store.DeleteAsync(first!.Id, CancellationToken.None);

        var next = await store.PeekOldestAsync(CancellationToken.None);
        Assert.Equal("second", next!.Text);
    }

    [Fact]
    public async Task Delete_of_the_only_reply_empties_the_outbox()
    {
        await EnqueueAsync(chatId: 1, "only");

        await using var dbContext = fixture.CreateContext();
        var store = new PostgresOutboxStore(dbContext, _time);
        var message = await store.PeekOldestAsync(CancellationToken.None);
        await store.DeleteAsync(message!.Id, CancellationToken.None);

        Assert.Null(await store.PeekOldestAsync(CancellationToken.None));
    }

    private async Task EnqueueAsync(long chatId, string text)
    {
        await using var dbContext = fixture.CreateContext();
        await new PostgresOutboxStore(dbContext, _time).EnqueueAsync(chatId, text, CancellationToken.None);
    }
}
