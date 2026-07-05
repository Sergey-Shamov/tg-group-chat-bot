using Gcb.Core.Updates;
using Gcb.Database;
using Microsoft.EntityFrameworkCore;
using Telegram.Bot.Types;

namespace Gcb.Database.Tests;

/// <summary> End-to-end ingest against real PostgreSQL: a Telegram update maps, persists, and is claimable. </summary>
public sealed class IngestEndToEndTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await using var dbContext = fixture.CreateContext();
        await dbContext.ChatUpdates.ExecuteDeleteAsync();
        await dbContext.ChatLocks.ExecuteDeleteAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task A_polled_text_message_maps_persists_and_is_claimable()
    {
        var update = new Update
        {
            Id = 4242,
            Message = new Message
            {
                Chat = new Chat { Id = 777 },
                From = new User { Id = 55, Username = "alice" },
                Text = "end to end",
                Date = DateTime.UnixEpoch,
            },
        };

        var mapped = ChatUpdateMapper.Map(update);
        Assert.NotNull(mapped);

        await using (var writeContext = fixture.CreateContext())
        {
            var store = new PostgresMessageStore(writeContext, TimeProvider.System);
            await store.AppendAsync(mapped, CancellationToken.None);
        }

        await using var readContext = fixture.CreateContext();
        var readStore = new PostgresMessageStore(readContext, TimeProvider.System);
        var batch = await readStore.ClaimAsync(CancellationToken.None);

        Assert.NotNull(batch);
        Assert.Equal(777, batch.ChatId);
        var only = Assert.Single(batch.Updates);
        Assert.Equal(4242, only.Update.UpdateId);
        Assert.Equal("end to end", only.Update.Text);
        Assert.Equal("alice", only.Update.SenderUsername);
        Assert.Equal(ChatUpdateKind.TextMessage, only.Update.Kind);
    }
}
