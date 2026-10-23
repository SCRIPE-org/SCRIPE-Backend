namespace Core.Application.Abstractions;

/// <summary>
/// Abstraction for provider-backed lease locks across multiple application instances.
/// <para>
/// In monolith mode: uses <c>SemaphoreSlim</c> (in-process).
/// In distributed mode: uses the configured distributed provider.
/// A lease has no fencing token: if work outlives the lease, another worker may acquire the same
/// resource while the first worker is still running. Callers must keep effects idempotent or use
/// storage-level concurrency controls where overlap could duplicate consequential work.
/// </para>
/// <example>
/// <code>
/// await using var lockHandle = await _lock.TryAcquireAsync(
///     $"process-order:{orderId}",
///     expiry: TimeSpan.FromMinutes(1)
/// );
/// if (lockHandle is null)
/// {
///     // Another worker currently holds the lease
///     return Result.Failure("Resource is locked");
/// }
/// // The lease reduces overlap while held; it does not guarantee exactly-once execution.
/// await ProcessOrder(orderId);
/// // Lease is released when the handle is disposed, unless it expired first.
/// </code>
/// </example>
/// </summary>
public interface IDistributedLock
{
    /// <summary>
    /// Try to acquire a distributed lock. Returns null if the lock cannot be acquired.
    /// The lock is released when the returned handle is disposed.
    /// </summary>
    /// <param name="resource">Resource key to lock (e.g., "process-order:123")</param>
    /// <param name="expiry">Requested lease lifetime; after expiry another worker may acquire the resource.</param>
    /// <param name="ct">Cancellation token</param>
    /// <returns>A disposable lock handle, or null if the lock is already held</returns>
    Task<IAsyncDisposable?> TryAcquireAsync(
        string resource,
        TimeSpan expiry,
        CancellationToken ct = default
    );

    /// <summary>
    /// Acquire a distributed lock, waiting up to <paramref name="waitTimeout"/> for it to become available.
    /// Throws <see cref="TimeoutException"/> if the lock cannot be acquired within the timeout.
    /// </summary>
    /// <param name="resource">Resource key to lock</param>
    /// <param name="expiry">Maximum time the lock is held</param>
    /// <param name="waitTimeout">Polling wait budget. An in-flight provider request may complete later; a late lease is discarded.</param>
    /// <param name="ct">Cancellation token</param>
    /// <returns>A disposable lock handle</returns>
    /// <exception cref="TimeoutException">If the lock cannot be acquired within the timeout</exception>
    Task<IAsyncDisposable> AcquireAsync(
        string resource,
        TimeSpan expiry,
        TimeSpan waitTimeout,
        CancellationToken ct = default
    );
}
