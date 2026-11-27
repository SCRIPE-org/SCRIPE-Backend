using System.Diagnostics;
using Core.Application.Abstractions;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Core.Infrastructure.Locking;

/// <summary>
/// Redis-backed lease lock using StackExchange.Redis LockTake/LockRelease.
/// Use for multi-instance deployments where in-memory locks won't work.
/// <para>
/// Configuration: <c>"DistributedLock": { "Provider": "Redis" }</c>
/// Requires an existing <see cref="IConnectionMultiplexer"/> registration (already configured for caching).
/// </para>
/// </summary>
public class RedisDistributedLock : IDistributedLock
{
    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<RedisDistributedLock> _logger;

    public RedisDistributedLock(IConnectionMultiplexer redis, ILogger<RedisDistributedLock> logger)
    {
        _redis = redis;
        _logger = logger;
    }

    public async Task<IAsyncDisposable?> TryAcquireAsync(
        string resource,
        TimeSpan expiry,
        CancellationToken ct = default
    )
    {
        var db = _redis.GetDatabase();
        var lockKey = $"lock:{resource}";
        var lockValue = Guid.NewGuid().ToString(); // Unique value to prevent accidental release by another instance

        if (await TryTakeAsync(db, lockKey, lockValue, expiry, ct))
        {
            _logger.LogDebug("Acquired Redis lock {Resource} (expiry: {Expiry})", resource, expiry);
            return new RedisLockHandle(db, lockKey, lockValue, _logger);
        }

        _logger.LogDebug("Redis lock {Resource} is already held, cannot acquire", resource);
        return null;
    }

    public async Task<IAsyncDisposable> AcquireAsync(
        string resource,
        TimeSpan expiry,
        TimeSpan waitTimeout,
        CancellationToken ct = default
    )
    {
        var db = _redis.GetDatabase();
        var lockKey = $"lock:{resource}";
        var lockValue = Guid.NewGuid().ToString();

        var elapsed = Stopwatch.StartNew();
        var retryDelay = TimeSpan.FromMilliseconds(50);

        while (elapsed.Elapsed < waitTimeout)
        {
            ct.ThrowIfCancellationRequested();

            if (await TryTakeAsync(db, lockKey, lockValue, expiry, ct))
            {
                if (elapsed.Elapsed >= waitTimeout)
                {
                    await db.LockReleaseAsync(lockKey, lockValue);
                    throw CreateAcquireTimeout(resource, waitTimeout);
                }

                _logger.LogDebug(
                    "Acquired Redis lock {Resource} (expiry: {Expiry})",
                    resource,
                    expiry
                );
                return new RedisLockHandle(db, lockKey, lockValue, _logger);
            }

            var remaining = waitTimeout - elapsed.Elapsed;
            if (remaining <= TimeSpan.Zero)
                break;

            await Task.Delay(retryDelay < remaining ? retryDelay : remaining, ct);

            // Exponential backoff capped at 500ms
            retryDelay = TimeSpan.FromMilliseconds(Math.Min(retryDelay.TotalMilliseconds * 2, 500));
        }

        throw CreateAcquireTimeout(resource, waitTimeout);
    }

    private static TimeoutException CreateAcquireTimeout(string resource, TimeSpan waitTimeout) =>
        new($"Could not acquire Redis lock on '{resource}' within {waitTimeout.TotalSeconds}s");

    private static async Task<bool> TryTakeAsync(
        IDatabase db,
        RedisKey lockKey,
        RedisValue lockValue,
        TimeSpan expiry,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        // StackExchange.Redis does not accept a cancellation token for LockTakeAsync. Observe
        // cancellation immediately after the command completes, and release any lease that was
        // acquired while the caller was waiting so cancellation cannot orphan a live lock.
        var acquired = await db.LockTakeAsync(lockKey, lockValue, expiry);
        if (cancellationToken.IsCancellationRequested)
        {
            if (acquired)
                await db.LockReleaseAsync(lockKey, lockValue);

            cancellationToken.ThrowIfCancellationRequested();
        }

        return acquired;
    }

    /// <summary>
    /// Redis lock handle — releases the lock via LockRelease on dispose
    /// </summary>
    private sealed class RedisLockHandle : IAsyncDisposable
    {
        private readonly IDatabase _db;
        private readonly string _lockKey;
        private readonly string _lockValue;
        private readonly ILogger _logger;
        private int _disposed;

        public RedisLockHandle(IDatabase db, string lockKey, string lockValue, ILogger logger)
        {
            _db = db;
            _lockKey = lockKey;
            _lockValue = lockValue;
            _logger = logger;
        }

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.CompareExchange(ref _disposed, 1, 0) == 0)
            {
                await _db.LockReleaseAsync(_lockKey, _lockValue);
                _logger.LogDebug("Released Redis lock {LockKey}", _lockKey);
            }
        }
    }
}

/// <summary>
/// Configuration options for distributed locking
/// </summary>
public class DistributedLockOptions
{
    public const string SectionName = "DistributedLock";

    /// <summary>
    /// Provider: "InMemory" (default) or "Redis"
    /// </summary>
    public string Provider { get; set; } = "InMemory";

    /// <summary>
    /// Explicit opt-in allowing <c>InMemoryDistributedLock</c> in single-instance Production deployments
    /// even when <c>Cache:Mode</c> is <c>Redis</c>. Defaults to <see langword="false"/> (fail-closed).
    /// </summary>
    public bool AllowInMemoryForSingleInstance { get; set; } = false;
}
