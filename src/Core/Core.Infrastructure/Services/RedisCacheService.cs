using System.Text.Json;
using Core.Application.Abstractions;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Redis cache service implementation (optional, requires Redis connection).
/// </summary>
public sealed class RedisCacheService : ICacheService
{
    private readonly IDistributedCache _cache;
    private readonly ILogger<RedisCacheService> _logger;

    public RedisCacheService(IDistributedCache cache, ILogger<RedisCacheService> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
        where T : class
    {
        var data = await _cache.GetStringAsync(key, ct);
        if (string.IsNullOrEmpty(data))
        {
            return null;
        }

        return JsonSerializer.Deserialize<T>(data);
    }

    public async Task SetAsync<T>(
        string key,
        T value,
        TimeSpan? expiration = null,
        CancellationToken ct = default
    )
        where T : class
    {
        var options = new DistributedCacheEntryOptions();

        if (expiration.HasValue)
        {
            options.AbsoluteExpirationRelativeToNow = expiration;
        }
        else
        {
            options.SlidingExpiration = TimeSpan.FromMinutes(30);
        }

        var json = JsonSerializer.Serialize(value);
        await _cache.SetStringAsync(key, json, options, ct);

        _logger.LogDebug("Redis cache set: {Key}", key);
    }

    public async Task RemoveAsync(string key, CancellationToken ct = default)
    {
        await _cache.RemoveAsync(key, ct);
        _logger.LogDebug("Redis cache removed: {Key}", key);
    }

    public Task RemoveByPrefixAsync(string prefix, CancellationToken ct = default)
    {
        // Note: Redis SCAN for pattern deletion requires StackExchange.Redis directly
        // This is a simplified version - full implementation would use IConnectionMultiplexer
        _logger.LogWarning(
            "RemoveByPrefixAsync is not fully supported in distributed cache. Consider using StackExchange.Redis directly for pattern deletion."
        );
        return Task.CompletedTask;
    }

    public async Task<bool> ExistsAsync(string key, CancellationToken ct = default)
    {
        var data = await _cache.GetAsync(key, ct);
        return data is not null;
    }

    public async Task<T> GetOrCreateAsync<T>(
        string key,
        Func<Task<T>> factory,
        TimeSpan? expiration = null,
        CancellationToken ct = default
    )
        where T : class
    {
        var cached = await GetAsync<T>(key, ct);
        if (cached is not null)
        {
            return cached;
        }

        var value = await factory();
        await SetAsync(key, value, expiration, ct);
        return value;
    }
}
