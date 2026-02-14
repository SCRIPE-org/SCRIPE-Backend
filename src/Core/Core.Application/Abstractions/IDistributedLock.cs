namespace Core.Application.Abstractions;

/// <summary>
/// Abstraction for distributed locking across multiple instances.
/// <para>
/// In monolith mode: uses <c>SemaphoreSlim</c> (in-process).
/// In distributed mode: uses Redis RedLock algorithm.
/// </para>
/// <example>
/// <code>
/// await using var lockHandle = await _lock.TryAcquireAsync(
///     $"process-order:{orderId}",
///     expiry: TimeSpan.FromMinutes(1)
/// );
/// if (lockHandle is null)
/// {
///     // Another instance is processing this order
///     return Result.Failure("Resource is locked");
/// }
/// // Critical section — guaranteed single execution
/// await ProcessOrder(orderId);
/// // Lock released automatically when handle is disposed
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
    /// <param name="expiry">Maximum time the lock is held (auto-release safety net)</param>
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
    /// <param name="waitTimeout">Maximum time to wait for lock acquisition</param>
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
