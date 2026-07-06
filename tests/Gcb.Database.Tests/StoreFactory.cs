using Gcb.Core.Configuration;
using Microsoft.Extensions.Options;

namespace Gcb.Database.Tests;

/// <summary> Builds <see cref="PostgresMessageStore"/> instances for tests with a chosen lease duration. </summary>
internal static class StoreFactory
{
    /// <summary> A long default lease, so locks never expire mid-test unless a test sets a short one deliberately. </summary>
    private static readonly TimeSpan DefaultLease = TimeSpan.FromMinutes(5);

    /// <summary> Creates a store over the given context and time provider, with the given lease (default: long). </summary>
    public static PostgresMessageStore Create(
        MessageStoreDbContext dbContext,
        TimeProvider timeProvider,
        TimeSpan? leaseDuration = null) =>
        new(dbContext, timeProvider, Options.Create(new ProcessingOptions { LockTimeout = leaseDuration ?? DefaultLease }));
}
