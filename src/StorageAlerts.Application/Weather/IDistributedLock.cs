namespace StorageAlerts.Application.Weather;

/// <summary>
/// A lock shared by ALL processes (API + Worker, or two Worker instances).
/// An in-memory lock (e.g. SemaphoreSlim) would only protect one process, so the
/// implementation lives in the database.
/// </summary>
public interface IDistributedLock
{
    /// <summary>
    /// Tries to take the lock WITHOUT waiting. Returns a handle (dispose it to release the lock),
    /// or null if someone else holds it.
    /// </summary>
    Task<IAsyncDisposable?> TryAcquireAsync(string lockName, CancellationToken ct);
}
