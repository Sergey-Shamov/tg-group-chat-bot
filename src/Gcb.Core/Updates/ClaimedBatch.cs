namespace Gcb.Core.Updates;

/// <summary> A claimed batch of one chat's pending updates, held exclusively until completed. </summary>
public sealed class ClaimedBatch
{
    /// <summary> Id of the claimed chat; exclusive to this claim until it is completed. </summary>
    public required long ChatId { get; init; }

    /// <summary> When the claim was taken. </summary>
    public required DateTimeOffset ClaimedAt { get; init; }

    /// <summary> The claimed updates, paired with their store row ids so completion removes exactly these. </summary>
    public required IReadOnlyList<ClaimedUpdate> Updates { get; init; }
}

/// <summary> A single claimed update and its store row id. </summary>
public sealed class ClaimedUpdate
{
    /// <summary> Store row id, used to remove exactly this update on completion. </summary>
    public required long RowId { get; init; }

    /// <summary> The update in the application's shape. </summary>
    public required ChatUpdate Update { get; init; }
}
