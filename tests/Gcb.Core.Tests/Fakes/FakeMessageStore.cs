using System.Collections.Concurrent;
using Gcb.Core.History;
using Gcb.Core.Updates;

namespace Gcb.Core.Tests.Fakes;

/// <summary>
///     In-memory <see cref="IMessageStore"/> for testing the processing loop and stage without a database. Claims hand
///     out queued batches in order; completes and defers are recorded so tests can assert what the loop did.
/// </summary>
public sealed class FakeMessageStore : IMessageStore
{
    private readonly ConcurrentQueue<ClaimedBatch> _claims = new();

    /// <summary> Chat ids whose claims were completed, in order. </summary>
    public List<long> Completed { get; } = [];

    /// <summary> The bot reply passed to the most recent completion (null when none was passed). </summary>
    public ChatHistoryMessage? LastBotReply { get; private set; }

    /// <summary> Deferrals recorded as (chat id, until), in order. </summary>
    public List<(long ChatId, DateTimeOffset Until)> Deferred { get; } = [];

    /// <summary> The nearest deferral the store reports to the loop, if any. </summary>
    public DateTimeOffset? NearestDeferral { get; set; }

    /// <summary> Queues a batch to be returned by a future claim. </summary>
    public void EnqueueClaim(ClaimedBatch batch) => _claims.Enqueue(batch);

    public Task AppendAsync(ChatUpdate update, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<ClaimedBatch?> ClaimAsync(CancellationToken cancellationToken) =>
        Task.FromResult(_claims.TryDequeue(out var batch) ? batch : null);

    public Task CompleteAsync(ClaimedBatch batch, ChatHistoryMessage? botReply, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Completed.Add(batch.ChatId);
        LastBotReply = botReply;
        return Task.CompletedTask;
    }

    public Task DeferAsync(long chatId, DateTimeOffset delayedUntil, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Deferred.Add((chatId, delayedUntil));
        return Task.CompletedTask;
    }

    public Task<DateTimeOffset?> NearestDeferralAsync(CancellationToken cancellationToken) =>
        Task.FromResult(NearestDeferral);
}
