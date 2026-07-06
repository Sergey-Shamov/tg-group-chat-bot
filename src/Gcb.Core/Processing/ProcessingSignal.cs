namespace Gcb.Core.Processing;

/// <summary>
///     An in-process wake signal between the ingest path and the processing loop. Ingest raises it when updates land;
///     the loop waits on it while idle and resumes when signalled or when its timeout elapses. Coalescing: many raises
///     before a wait count as one, so a burst wakes the loop once.
/// </summary>
public sealed class ProcessingSignal : IDisposable
{
    private readonly SemaphoreSlim _semaphore = new(0, 1);

    /// <summary> Wakes the loop. Extra raises before the loop wakes are coalesced into one. </summary>
    public void Signal()
    {
        try
        {
            _semaphore.Release();
        }
        catch (SemaphoreFullException)
        {
            // Already signalled and not yet consumed; the pending wake covers this raise.
        }
    }

    /// <summary> Waits until signalled or the timeout elapses. Returns true if signalled, false on timeout. </summary>
    public Task<bool> WaitAsync(TimeSpan timeout, CancellationToken cancellationToken) =>
        _semaphore.WaitAsync(timeout, cancellationToken);

    public void Dispose() => _semaphore.Dispose();
}
