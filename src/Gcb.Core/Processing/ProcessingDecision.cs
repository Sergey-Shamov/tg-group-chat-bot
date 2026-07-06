namespace Gcb.Core.Processing;

/// <summary> What to do with a claimed chat: process its updates now, or defer it and wait for a better moment. </summary>
public enum ProcessingDecision
{
    /// <summary> Process the chat's pending updates now. </summary>
    ProcessNow,

    /// <summary> Defer the chat: release it and leave its updates, to be reconsidered after the deferral. </summary>
    Defer,
}
