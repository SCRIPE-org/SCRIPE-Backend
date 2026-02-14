using System.Collections.Concurrent;
using Core.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Locking;

/// <summary>
/// In-memory distributed lock using <see cref="SemaphoreSlim"/>.
/// Default for monolith mode (single-instance deployments).
/// <para>
/// Each resource key gets its own semaphore. Semaphores are cached in a
/// <see cref="ConcurrentDictionary{TKey,TValue}"/> for thread-safe access.
/// </para>
/// </summary>
public class InMemoryDistributedLock : IDistributedLock
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Locks = new();
    private readonly ILogger<InMemoryDistributedLock> _logger;

    public InMemoryDistributedLock(ILogger<InMemoryDistributedLock> logger)
    {
        _logger = logger;
    }

    public async Task<IAsyncDisposable?> TryAcquireAsync(
        string resource,
        TimeSpan expiry,
        CancellationToken ct = default
    )
    {
        var semaphore = Locks.GetOrAdd(resource, _ => new SemaphoreSlim(1, 1));

        if (!await semaphore.WaitAsync(TimeSpan.Zero, ct))
        {
            _logger.LogDebug("Lock {Resource} is already held, cannot acquire", resource);
            return null;
        }

        _logger.LogDebug("Acquired lock {Resource} (expiry: {Expiry})", resource, expiry);
        return new LockHandle(resource, semaphore, expiry, _logger);
    }

    public async Task<IAsyncDisposable> AcquireAsync(
        string resource,
        TimeSpan expiry,
        TimeSpan waitTimeout,
        CancellationToken ct = default
    )
    {
        var semaphore = Locks.GetOrAdd(resource, _ => new SemaphoreSlim(1, 1));

        if (!await semaphore.WaitAsync(waitTimeout, ct))
        {
            throw new TimeoutException(
                $"Could not acquire lock on '{resource}' within {waitTimeout.TotalSeconds}s"
            );
        }

        _logger.LogDebug("Acquired lock {Resource} (expiry: {Expiry})", resource, expiry);
        return new LockHandle(resource, semaphore, expiry, _logger);
    }

    /// <summary>
    /// Auto-releasing lock handle with optional expiry timer
    /// </summary>
    private sealed class LockHandle : IAsyncDisposable
    {
        private readonly string _resource;
        private readonly SemaphoreSlim _semaphore;
        private readonly ILogger _logger;
        private readonly CancellationTokenSource _expiryCts;
        private int _disposed;

        public LockHandle(string resource, SemaphoreSlim semaphore, TimeSpan expiry, ILogger logger)
        {
            _resource = resource;
            _semaphore = semaphore;
            _logger = logger;
            _expiryCts = new CancellationTokenSource();

            // Auto-release after expiry (safety net)
            _ = AutoReleaseAsync(expiry, _expiryCts.Token);
        }

        private async Task AutoReleaseAsync(TimeSpan expiry, CancellationToken ct)
        {
            try
            {
                await Task.Delay(expiry, ct);
                if (Interlocked.CompareExchange(ref _disposed, 1, 0) == 0)
                {
                    _semaphore.Release();
                    _logger.LogWarning(
                        "Lock {Resource} auto-released after expiry ({Expiry}). "
                            + "Consider increasing the expiry or optimizing the critical section.",
                        _resource,
                        expiry
                    );
                }
            }
            catch (OperationCanceledException)
            {
                // Expected when disposed before expiry
            }
        }

        public ValueTask DisposeAsync()
        {
            if (Interlocked.CompareExchange(ref _disposed, 1, 0) == 0)
            {
                _expiryCts.Cancel();
                _expiryCts.Dispose();
                _semaphore.Release();
                _logger.LogDebug("Released lock {Resource}", _resource);
            }

            return ValueTask.CompletedTask;
        }
    }
}
