using Gcb.Core.Agent;
using Gcb.Core.Outbox;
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

/// <summary> Returns a configured outcome and records the batch it was asked to consider. </summary>
public sealed class SpyAgent : IAgent
{
    /// <summary> The outcome the agent returns for each turn; defaults to a completed silent turn. </summary>
    public AgentOutcome Outcome { get; set; } = new() { Decision = AgentDecision.Silent, Completed = true };

    /// <summary> How many times the agent was invoked. </summary>
    public int ConsiderCount { get; private set; }

    public Task<AgentOutcome> ConsiderAsync(ClaimedBatch batch, IReadOnlyList<ChatUpdate> history, CancellationToken cancellationToken)
    {
        ConsiderCount++;
        return Task.FromResult(Outcome);
    }
}

/// <summary> Records replies enqueued for sending. </summary>
public sealed class SpyBotResponseSender : IBotResponseSender
{
    /// <summary> How many times a reply was enqueued for sending. </summary>
    public int EnqueueCount { get; private set; }

    /// <summary> The text of the most recently enqueued reply. </summary>
    public string? LastText { get; private set; }

    public Task EnqueueAsync(long chatId, string text, CancellationToken cancellationToken)
    {
        EnqueueCount++;
        LastText = text;
        return Task.CompletedTask;
    }
}
