using System.Collections.Concurrent;
using Core.Application.Abstractions;
using Core.Application.Common;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// In-memory cache service implementation (default, no Redis required).
/// P0.5: Uses per-key SemaphoreSlim to prevent cache stampede on GetOrCreateAsync.
/// P3.8: Bounded _keys tracking with configurable max to prevent unbounded growth.
/// </summary>
public sealed class MemoryCacheService : ICacheService
{
    private readonly IMemoryCache _cache;
    private readonly ILogger<MemoryCacheService> _logger;
    private readonly ConcurrentDictionary<string, long> _keys = new();
    private long _entryVersionSequence;

    // P0.5: Striped async lock pool to prevent cache stampede without eviction-dispose races
    private static readonly SemaphoreSlim[] GetOrCreateLockStripes = Enumerable
        .Range(0, 256)
        .Select(static _ => new SemaphoreSlim(1, 1))
        .ToArray();

    // Keep the atomic-add lock set bounded while allowing unrelated keys to proceed concurrently.
    private static readonly object[] AtomicAddLockStripes = Enumerable
        .Range(0, 256)
        .Select(static _ => new object())
        .ToArray();

    // P3.8: Max tracked keys — prevents unbounded growth in long-running processes
    private const int MaxTrackedKeys = 10_000;

    public MemoryCacheService(IMemoryCache cache, ILogger<MemoryCacheService> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    public Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
        where T : class
    {
        var value = _cache.Get<T>(key);
        return Task.FromResult(value);
    }

    public Task SetAsync<T>(
        string key,
        T value,
        TimeSpan? expiration = null,
        CancellationToken ct = default
    )
        where T : class
    {
        ct.ThrowIfCancellationRequested();
        SetValue(key, value, expiration);
        return Task.CompletedTask;
    }

    public Task<bool> TryAddAsync<T>(
        string key,
        T value,
        TimeSpan? expiration = null,
        CancellationToken ct = default
    )
        where T : class
    {
        ct.ThrowIfCancellationRequested();
        var stripe = AtomicAddLockStripes[
            (StringComparer.Ordinal.GetHashCode(key) & int.MaxValue) % AtomicAddLockStripes.Length
        ];

        lock (stripe)
        {
            ct.ThrowIfCancellationRequested();
            if (_cache.TryGetValue(key, out _))
                return Task.FromResult(false);

            SetValue(key, value, expiration);
            return Task.FromResult(true);
        }
    }

    public Task<long> SetMaxAsync(
        string key,
        long value,
        TimeSpan? expiration = null,
        CancellationToken ct = default
    )
    {
        ct.ThrowIfCancellationRequested();
        var stripe = AtomicAddLockStripes[
            (StringComparer.Ordinal.GetHashCode(key) & int.MaxValue) % AtomicAddLockStripes.Length
        ];
        lock (stripe)
        {
            ct.ThrowIfCancellationRequested();
            var current = _cache.Get<NumericValue>(key)?.Value;
            var maximum = current.HasValue ? Math.Max(current.Value, value) : value;
            if (!current.HasValue || maximum != current.Value)
                SetValue(key, new NumericValue(maximum), expiration);
            return Task.FromResult(maximum);
        }
    }

    public Task<long?> GetLongAsync(string key, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_cache.Get<NumericValue>(key)?.Value);
    }

    private sealed record NumericValue(long Value);

    private void SetValue<T>(string key, T value, TimeSpan? expiration)
        where T : class
    {
        var options = new MemoryCacheEntryOptions();

        if (expiration.HasValue)
        {
            options.AbsoluteExpirationRelativeToNow = expiration;
        }
        else
        {
            options.SlidingExpiration = TimeSpan.FromMinutes(30);
        }

        var entryVersion = Interlocked.Increment(ref _entryVersionSequence);

        options.RegisterPostEvictionCallback(
            (k, v, reason, state) =>
            {
                if (reason == EvictionReason.Replaced)
                {
                    return;
                }

                if (k is string keyStr && state is long evictedVersion)
                {
                    // Guard against delayed thread-pool callbacks from prior/removed entries
                    // wiping a newer entry for the same key out of _keys.
                    _keys.TryRemove(KeyValuePair.Create(keyStr, evictedVersion));
                }
            },
            entryVersion
        );

        _cache.Set(key, value, options);
        _keys.AddOrUpdate(
            key,
            static (_, ver) => ver,
            static (_, existing, ver) => Math.Max(existing, ver),
            entryVersion
        );

        // P3.8: Evict oldest tracked keys if we exceed the limit
        if (_keys.Count > MaxTrackedKeys)
        {
            EvictOldestKeys();
        }

        _logger.LogDebug("Cache set: {Key}", key);
    }

    public Task RemoveAsync(string key, CancellationToken ct = default)
    {
        _cache.Remove(key);
        _keys.TryRemove(key, out _);
        _logger.LogDebug("Cache removed: {Key}", key);
        return Task.CompletedTask;
    }

    public Task RemoveByPrefixAsync(string prefix, CancellationToken ct = default)
    {
        var keysToRemove = _keys
            .Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal))
            .ToList();

        foreach (var key in keysToRemove)
        {
            _cache.Remove(key);
            _keys.TryRemove(key, out _);
        }

        _logger.LogDebug(
            "Cache removed by prefix: {Prefix}, count: {Count}",
            prefix,
            keysToRemove.Count
        );
        return Task.CompletedTask;
    }

    public Task<bool> ExistsAsync(string key, CancellationToken ct = default)
    {
        var exists = _cache.TryGetValue(key, out _);
        return Task.FromResult(exists);
    }

    /// <summary>
    /// Get or create with per-key lock to prevent cache stampede.
    /// P0.5: When 100 requests arrive for the same expired key simultaneously,
    /// only ONE executes the factory; the other 99 wait and receive the cached result.
    /// </summary>
    public async Task<T> GetOrCreateAsync<T>(
        string key,
        Func<Task<T>> factory,
        TimeSpan? expiration = null,
        CancellationToken ct = default
    )
        where T : class
    {
        // Fast path: return cached value without locking
        var cached = await GetAsync<T>(key, ct);
        if (cached is not null)
        {
            return cached;
        }

        // Slow path: acquire striped lock to prevent stampede without eviction-dispose races
        var semaphore = GetOrCreateLockStripes[
            (StringComparer.Ordinal.GetHashCode(key) & int.MaxValue) % GetOrCreateLockStripes.Length
        ];
        await semaphore.WaitAsync(ct);
        try
        {
            // Double-check after acquiring lock (another thread may have populated cache)
            cached = await GetAsync<T>(key, ct);
            if (cached is not null)
            {
                return cached;
            }

            var value = await factory();
            await SetAsync(key, value, expiration, ct);
            return value;
        }
        finally
        {
            semaphore.Release();
        }
    }

    /// <summary>
    /// P3.8: Evict half of tracked keys when count exceeds MaxTrackedKeys.
    /// Since ConcurrentDictionary doesn't preserve insertion order, we evict
    /// a random subset. IMemoryCache eviction callbacks will clean up _locks.
    /// </summary>
    private void EvictOldestKeys()
    {
        var keysToEvict = _keys.Keys.Take(_keys.Count / 2).ToList();
        foreach (var key in keysToEvict)
        {
            _cache.Remove(key); // Triggers PostEvictionCallback → removes from _keys + _locks
        }

        _logger.LogInformation(
            "P3.8: Evicted {Count} tracked cache keys (exceeded {Max} limit)",
            keysToEvict.Count,
            MaxTrackedKeys
        );
    }
}
