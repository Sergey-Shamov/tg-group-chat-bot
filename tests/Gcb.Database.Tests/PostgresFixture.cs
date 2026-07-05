using Gcb.Database;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace Gcb.Database.Tests;

/// <summary> Spins up a PostgreSQL container once per test class and applies the store's migrations to it. </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder()
        .WithImage("postgres:17")
        .Build();

    /// <summary> Connection string for the running container. </summary>
    public string ConnectionString => _container.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using var dbContext = CreateContext();
        await dbContext.Database.MigrateAsync();
    }

    public async Task DisposeAsync() => await _container.DisposeAsync();

    /// <summary> Creates a fresh context bound to the container database. </summary>
    public MessageStoreDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<MessageStoreDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;

        return new MessageStoreDbContext(options);
    }
}
