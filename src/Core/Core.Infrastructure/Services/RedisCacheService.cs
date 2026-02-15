using System.Text.Json;
using Core.Application.Abstractions;
using Core.Infrastructure.Converters;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Core.Infrastructure.Services;

/// <summary>
/// Redis cache service implementation (optional, requires Redis connection).
/// </summary>
public sealed class RedisCacheService : ICacheService
{
    private readonly IDistributedCache _cache;
    private readonly IConnectionMultiplexer _connectionMultiplexer;
    private readonly ILogger<RedisCacheService> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Converters = { new ResultJsonConverterFactory() },
        PropertyNameCaseInsensitive = true,
    };

    public RedisCacheService(
        IDistributedCache cache,
        IConnectionMultiplexer connectionMultiplexer,
        ILogger<RedisCacheService> logger
    )
    {
        _cache = cache;
        _connectionMultiplexer = connectionMultiplexer;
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

        return JsonSerializer.Deserialize<T>(data, JsonOptions);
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

        var json = JsonSerializer.Serialize(value, JsonOptions);
        await _cache.SetStringAsync(key, json, options, ct);

        _logger.LogDebug("Redis cache set: {Key}", key);
    }

    public async Task RemoveAsync(string key, CancellationToken ct = default)
    {
        await _cache.RemoveAsync(key, ct);
        _logger.LogDebug("Redis cache removed: {Key}", key);
    }

    public async Task RemoveByPrefixAsync(string prefix, CancellationToken ct = default)
    {
        var server = _connectionMultiplexer.GetServer(
            _connectionMultiplexer.GetEndPoints().FirstOrDefault()
        );
        if (server == null)
            return;

        var db = _connectionMultiplexer.GetDatabase();

        // Safe pattern scan
        // Note: Keys() blocks in some redis versions/configs, but SCAN is safer.
        // StackExchange.Redis uses SCAN internally for Keys()
        var keys = server.Keys(pattern: $"{prefix}*");

        var tasks = new List<Task>();
        foreach (var key in keys)
        {
            tasks.Add(db.KeyDeleteAsync(key));
        }

        await Task.WhenAll(tasks);

        _logger.LogInformation("Redis cache cleared prefix: {Prefix}", prefix);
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
