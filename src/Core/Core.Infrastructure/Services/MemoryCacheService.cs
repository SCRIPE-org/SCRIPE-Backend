using System.Collections.Concurrent;
using Core.Application.Abstractions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// In-memory cache service implementation (default, no Redis required).
/// P0.5: Uses per-key SemaphoreSlim to prevent cache stampede on GetOrCreateAsync.
/// </summary>
public sealed class MemoryCacheService : ICacheService
{
    private readonly IMemoryCache _cache;
    private readonly ILogger<MemoryCacheService> _logger;
    private readonly ConcurrentDictionary<string, byte> _keys = new();

    // P0.5: Per-key lock to prevent cache stampede
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new();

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
        var options = new MemoryCacheEntryOptions();

        if (expiration.HasValue)
        {
            options.AbsoluteExpirationRelativeToNow = expiration;
        }
        else
        {
            options.SlidingExpiration = TimeSpan.FromMinutes(30);
        }

        options.RegisterPostEvictionCallback(
            (k, v, reason, state) =>
            {
                var keyStr = k.ToString()!;
                _keys.TryRemove(keyStr, out _);
                // Clean up lock when entry is evicted
                if (_locks.TryRemove(keyStr, out var semaphore))
                {
                    semaphore.Dispose();
                }
            }
        );

        _cache.Set(key, value, options);
        _keys.TryAdd(key, 0);

        _logger.LogDebug("Cache set: {Key}", key);
        return Task.CompletedTask;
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

        // Slow path: acquire per-key lock to prevent stampede
        var semaphore = _locks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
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
}
