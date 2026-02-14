using Core.Application.Abstractions;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Core.Infrastructure.Locking;

/// <summary>
/// Redis-based distributed lock using StackExchange.Redis LockTake/LockRelease.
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

        if (await db.LockTakeAsync(lockKey, lockValue, expiry))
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

        var deadline = DateTime.UtcNow.Add(waitTimeout);
        var retryDelay = TimeSpan.FromMilliseconds(50);

        while (DateTime.UtcNow < deadline)
        {
            ct.ThrowIfCancellationRequested();

            if (await db.LockTakeAsync(lockKey, lockValue, expiry))
            {
                _logger.LogDebug(
                    "Acquired Redis lock {Resource} (expiry: {Expiry})",
                    resource,
                    expiry
                );
                return new RedisLockHandle(db, lockKey, lockValue, _logger);
            }

            await Task.Delay(retryDelay, ct);

            // Exponential backoff capped at 500ms
            retryDelay = TimeSpan.FromMilliseconds(Math.Min(retryDelay.TotalMilliseconds * 2, 500));
        }

        throw new TimeoutException(
            $"Could not acquire Redis lock on '{resource}' within {waitTimeout.TotalSeconds}s"
        );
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
}
