using Gcb.Core.Configuration;
using Gcb.Core.Updates;
using Microsoft.Extensions.Options;

namespace Gcb.Core.Processing;

/// <summary>
///     Decides whether a claimed chat should be processed now or deferred, from its pending updates and the bot's
///     identity. Processes at once when the bot is addressed or the oldest update has waited past the cap; otherwise
///     defers while the chat is too active — messages arriving faster than the minimum gap, or a lone message that
///     has not yet settled into context.
/// </summary>
public sealed class ProcessingDecisionMaker(
    BotIdentity botIdentity,
    TimeProvider timeProvider,
    IOptions<ProcessingOptions> options)
{
    private readonly ProcessingOptions _options = options.Value;

    /// <summary> Decides the outcome for a claimed batch of one chat's pending updates. </summary>
    public ProcessingDecision Decide(ClaimedBatch batch)
    {
        var updates = batch.Updates.Select(claimed => claimed.Update).ToList();

        if (AddressDetector.AddressesBot(updates, botIdentity.Username))
        {
            return ProcessingDecision.ProcessNow;
        }

        var now = timeProvider.GetUtcNow();
        var messageTimes = updates
            .Select(update => update.MessageTimestamp)
            .OfType<DateTimeOffset>()
            .OrderBy(timestamp => timestamp)
            .ToList();

        if (WaitedPastCap(messageTimes, now))
        {
            return ProcessingDecision.ProcessNow;
        }

        return IsTooActive(messageTimes, now) ? ProcessingDecision.Defer : ProcessingDecision.ProcessNow;
    }

    /// <summary> True when the oldest pending message has waited longer than the maximum. </summary>
    private bool WaitedPastCap(IReadOnlyList<DateTimeOffset> messageTimes, DateTimeOffset now) =>
        messageTimes.Count > 0 && now - messageTimes[0] > _options.MaxWait;

    /// <summary>
    ///     True when the chat is too active to speak into: messages in the recent window arrive faster than the
    ///     minimum average gap, or a lone recent message has just landed after silence and has not settled into
    ///     context. A chat with no recent messages has gone quiet and is not too active.
    /// </summary>
    private bool IsTooActive(IReadOnlyList<DateTimeOffset> messageTimes, DateTimeOffset now)
    {
        var windowStart = now - _options.ActivityWindow;
        var recent = messageTimes.Where(timestamp => timestamp >= windowStart).ToList();

        return recent.Count switch
        {
            0 => false, // Gone quiet; a settled lull to speak into.
            1 => true,  // A lone recent message after silence; wait to see if more follows.
            _ => (recent[^1] - recent[0]) / (recent.Count - 1) < _options.TooActiveAverageGap,
        };
    }
}
