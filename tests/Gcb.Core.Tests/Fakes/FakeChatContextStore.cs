using System.Collections.Concurrent;
using Gcb.Core.History;

namespace Gcb.Core.Tests.Fakes;

/// <summary> In-memory <see cref="IChatContextStore"/> for testing: one stored context string per chat. </summary>
public sealed class FakeChatContextStore : IChatContextStore
{
    private readonly ConcurrentDictionary<long, string> _contexts = new();

    /// <summary> How many times a context was written. </summary>
    public int WriteCount { get; private set; }

    /// <summary> When true, WriteAsync throws to simulate a persistence failure. </summary>
    public bool FailWrites { get; set; }

    /// <summary> Seeds a chat's stored context directly. </summary>
    public void Seed(long chatId, string content) => _contexts[chatId] = content;

    public Task<string?> ReadAsync(long chatId, CancellationToken cancellationToken) =>
        Task.FromResult(_contexts.TryGetValue(chatId, out var content) ? content : null);

    public Task WriteAsync(long chatId, string content, CancellationToken cancellationToken)
    {
        if (FailWrites)
            throw new InvalidOperationException("Simulated context write failure.");

        WriteCount++;
        _contexts[chatId] = content;
        return Task.CompletedTask;
    }
}
