using Gcb.Core.Processing;
using Gcb.Core.Updates;

namespace Gcb.Core.Tests.Fakes;

/// <summary> Records that the history read was requested, and returns nothing (as the real placeholder does). </summary>
public sealed class SpyChatHistoryReader : IChatHistoryReader
{
    /// <summary> How many times a recent-history read was requested. </summary>
    public int ReadCount { get; private set; }

    public Task<IReadOnlyList<ChatUpdate>> ReadRecentAsync(long chatId, TimeSpan window, CancellationToken cancellationToken)
    {
        ReadCount++;
        return Task.FromResult<IReadOnlyList<ChatUpdate>>([]);
    }
}

/// <summary> Records that the agent was asked to consider a batch, and does nothing else. </summary>
public sealed class SpyAgent : IAgent
{
    /// <summary> How many times the agent was invoked. </summary>
    public int ConsiderCount { get; private set; }

    public Task ConsiderAsync(ClaimedBatch batch, IReadOnlyList<ChatUpdate> history, CancellationToken cancellationToken)
    {
        ConsiderCount++;
        return Task.CompletedTask;
    }
}

/// <summary> Records any attempt to send a bot reply. In this change nothing should ever be sent. </summary>
public sealed class SpyBotResponseSender : IBotResponseSender
{
    /// <summary> How many times a reply was enqueued for sending. </summary>
    public int EnqueueCount { get; private set; }

    public Task EnqueueAsync(long chatId, string text, CancellationToken cancellationToken)
    {
        EnqueueCount++;
        return Task.CompletedTask;
    }
}
