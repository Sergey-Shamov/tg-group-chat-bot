using System.Diagnostics.CodeAnalysis;
using Gcb.Core.Updates;

namespace Gcb.Core.Processing;

// Placeholder seams for collaborators the processing stage will use once they exist. They have no behaviour in this
// change: the stage only logs what it would process. Each is fleshed out by a later change (agent, chat-history, outbox).

/// <summary> Reads recent chat history to give the agent context. Placeholder: returns nothing until chat-history exists. </summary>
public interface IChatHistoryReader
{
    /// <summary> Returns recent history for a chat within the given window; empty in this change. </summary>
    Task<IReadOnlyList<ChatUpdate>> ReadRecentAsync(long chatId, TimeSpan window, CancellationToken cancellationToken);
}

/// <summary> Decides whether and what the bot replies for a batch. Placeholder: does nothing until the agent exists. </summary>
public interface IAgent
{
    /// <summary> Considers the chat's updates and history; no-op in this change. </summary>
    Task ConsiderAsync(ClaimedBatch batch, IReadOnlyList<ChatUpdate> history, CancellationToken cancellationToken);
}

/// <summary> Sends the bot's reply at its own pace via an outbox. Placeholder: does nothing until sending exists. </summary>
public interface IBotResponseSender
{
    /// <summary> Enqueues a reply for a chat; no-op in this change. </summary>
    Task EnqueueAsync(long chatId, string text, CancellationToken cancellationToken);
}

/// <summary> No-op chat-history reader placeholder. </summary>
[ExcludeFromCodeCoverage]
public sealed class NullChatHistoryReader : IChatHistoryReader
{
    public Task<IReadOnlyList<ChatUpdate>> ReadRecentAsync(long chatId, TimeSpan window, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ChatUpdate>>([]);
}

/// <summary> No-op agent placeholder. </summary>
[ExcludeFromCodeCoverage]
public sealed class NullAgent : IAgent
{
    public Task ConsiderAsync(ClaimedBatch batch, IReadOnlyList<ChatUpdate> history, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}

/// <summary> No-op bot-response sender placeholder. </summary>
[ExcludeFromCodeCoverage]
public sealed class NullBotResponseSender : IBotResponseSender
{
    public Task EnqueueAsync(long chatId, string text, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}
