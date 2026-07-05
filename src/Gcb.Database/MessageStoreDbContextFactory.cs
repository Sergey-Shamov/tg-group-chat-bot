using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Gcb.Database;

/// <summary>
///     Design-time factory used by EF Core tooling (migrations) to construct the context without running the app.
///     The connection string is a design-time placeholder; the running app supplies the real one.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class MessageStoreDbContextFactory : IDesignTimeDbContextFactory<MessageStoreDbContext>
{
    public MessageStoreDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<MessageStoreDbContext>()
            .UseNpgsql("Host=localhost;Database=gcb;Username=postgres;Password=postgres")
            .Options;

        return new MessageStoreDbContext(options);
    }
}
