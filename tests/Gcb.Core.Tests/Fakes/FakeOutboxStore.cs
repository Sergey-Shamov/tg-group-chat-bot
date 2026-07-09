using System.Collections.Concurrent;
using Gcb.Core.Outbox;

namespace Gcb.Core.Tests.Fakes;

/// <summary> In-memory <see cref="IOutboxStore"/> for testing the sender/worker without a database. </summary>
public sealed class FakeOutboxStore : IOutboxStore
{
    private readonly ConcurrentQueue<OutboxMessage> _queued = new();
    private long _nextId = 1;

    /// <summary> Row ids deleted, in order. </summary>
    public List<long> Deleted { get; } = [];

    /// <summary> Seeds a queued reply and returns its assigned row id. </summary>
    public long Seed(long chatId, string text)
    {
        var id = _nextId++;
        _queued.Enqueue(new OutboxMessage { Id = id, ChatId = chatId, Text = text });
        return id;
    }

    public Task EnqueueAsync(long chatId, string text, CancellationToken cancellationToken)
    {
        Seed(chatId, text);
        return Task.CompletedTask;
    }

    public Task<OutboxMessage?> PeekOldestAsync(CancellationToken cancellationToken) =>
        Task.FromResult(_queued.TryPeek(out var message) ? message : null);

    public Task DeleteAsync(long id, CancellationToken cancellationToken)
    {
        Deleted.Add(id);
        // Remove the head if it matches (the sender only ever deletes the peeked head).
        if (_queued.TryPeek(out var head) && head.Id == id)
            _queued.TryDequeue(out _);
        return Task.CompletedTask;
    }
}
