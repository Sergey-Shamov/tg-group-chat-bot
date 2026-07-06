using Gcb.Database;
using Microsoft.EntityFrameworkCore;

namespace Gcb.Database.Tests;

/// <summary> Context store behaviour against real PostgreSQL: read returns the last written value, overwrite replaces it. </summary>
public sealed class PostgresChatContextStoreTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private readonly TimeProvider _time = TimeProvider.System;

    public async Task InitializeAsync()
    {
        await using var dbContext = fixture.CreateContext();
        await dbContext.ChatContext.ExecuteDeleteAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task ReadAsync_returns_null_for_a_chat_with_no_context()
    {
        Assert.Null(await ReadAsync(chatId: 1));
    }

    [Fact]
    public async Task WriteAsync_then_ReadAsync_returns_the_written_value()
    {
        await WriteAsync(chatId: 1, "the bot's working memory");

        Assert.Equal("the bot's working memory", await ReadAsync(chatId: 1));
    }

    [Fact]
    public async Task WriteAsync_overwrites_the_previous_value()
    {
        await WriteAsync(chatId: 1, "first");
        await WriteAsync(chatId: 1, "second");

        Assert.Equal("second", await ReadAsync(chatId: 1));
    }

    [Fact]
    public async Task Context_is_isolated_per_chat()
    {
        await WriteAsync(chatId: 1, "chat one");
        await WriteAsync(chatId: 2, "chat two");

        Assert.Equal("chat one", await ReadAsync(chatId: 1));
        Assert.Equal("chat two", await ReadAsync(chatId: 2));
    }

    private async Task<string?> ReadAsync(long chatId)
    {
        await using var dbContext = fixture.CreateContext();
        var store = new PostgresChatContextStore(dbContext, _time);
        return await store.ReadAsync(chatId, CancellationToken.None);
    }

    private async Task WriteAsync(long chatId, string content)
    {
        await using var dbContext = fixture.CreateContext();
        var store = new PostgresChatContextStore(dbContext, _time);
        await store.WriteAsync(chatId, content, CancellationToken.None);
    }
}
