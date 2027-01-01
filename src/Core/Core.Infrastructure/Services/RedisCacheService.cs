using System.Text.Json;
using Core.Application.Abstractions;
using Core.Infrastructure.Converters;
using Core.Infrastructure.Settings;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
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
    private readonly string _instanceName;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Converters = { new ResultJsonConverterFactory() },
        PropertyNameCaseInsensitive = true,
    };

    public RedisCacheService(
        IDistributedCache cache,
        IConnectionMultiplexer connectionMultiplexer,
        ILogger<RedisCacheService> logger,
        IOptions<CacheSettings>? cacheSettings = null
    )
    {
        _cache = cache;
        _connectionMultiplexer = connectionMultiplexer;
        _logger = logger;
        _instanceName = cacheSettings?.Value?.InstanceName ?? "app:";
    }

    private string QualifyKey(string key) =>
        string.IsNullOrEmpty(_instanceName) ? key : $"{_instanceName}{key}";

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

    public async Task<bool> TryAddAsync<T>(
        string key,
        T value,
        TimeSpan? expiration = null,
        CancellationToken ct = default
    )
        where T : class
    {
        ct.ThrowIfCancellationRequested();

        var qualifiedKey = QualifyKey(key);
        var serialized = JsonSerializer.Serialize(value, JsonOptions);
        var added = await _connectionMultiplexer
            .GetDatabase()
            .StringSetAsync(
                qualifiedKey,
                serialized,
                expiration ?? TimeSpan.FromMinutes(30),
                When.NotExists
            );

        if (added)
            _logger.LogDebug("Redis cache key atomically claimed: {Key}", qualifiedKey);

        return added;
    }

    public async Task<long> SetMaxAsync(
        string key,
        long value,
        TimeSpan? expiration = null,
        CancellationToken ct = default
    )
    {
        ct.ThrowIfCancellationRequested();
        const string script = """
            local current = redis.call('GET', KEYS[1])
            local candidate = tonumber(ARGV[1])
            if (not current) or candidate > tonumber(current) then
                redis.call('SET', KEYS[1], ARGV[1], 'PX', ARGV[2])
                return candidate
            end
            return tonumber(current)
            """;
        var ttl = expiration ?? TimeSpan.FromMinutes(30);
        var qualifiedKey = QualifyKey(key);
        var result = await _connectionMultiplexer
            .GetDatabase()
            .ScriptEvaluateAsync(
                script,
                [qualifiedKey],
                [
                    value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    Math.Max(1L, (long)ttl.TotalMilliseconds)
                        .ToString(System.Globalization.CultureInfo.InvariantCulture),
                ]
            );
        return (long)result;
    }

    public async Task<long?> GetLongAsync(string key, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var value = await _connectionMultiplexer.GetDatabase().StringGetAsync(QualifyKey(key));
        if (!value.HasValue)
            return null;
        return long.TryParse(
            value.ToString(),
            System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture,
            out var parsed
        ) && parsed >= 0
            ? parsed
            : null;
    }

    public async Task RemoveAsync(string key, CancellationToken ct = default)
    {
        await _cache.RemoveAsync(key, ct);
        _logger.LogDebug("Redis cache removed: {Key}", key);
    }

    public async Task RemoveByPrefixAsync(string prefix, CancellationToken ct = default)
    {
        var endpoints = _connectionMultiplexer.GetEndPoints();
        if (endpoints.Length == 0)
            return;

        var db = _connectionMultiplexer.GetDatabase();
        var qualifiedPrefix = QualifyKey(prefix);
        var pattern = $"{qualifiedPrefix}*";

        var servers = new List<IServer>(endpoints.Length);
        foreach (var endpoint in endpoints)
        {
            var server = _connectionMultiplexer.GetServer(endpoint);
            if (server is not null && !server.IsReplica)
            {
                servers.Add(server);
            }
        }

        var anyConnected = servers.Any(s => s.IsConnected);
        var disconnectedPrimaries = new List<string>();
        foreach (var server in servers)
        {
            if (anyConnected && !server.IsConnected)
            {
                disconnectedPrimaries.Add(server.EndPoint?.ToString() ?? "unknown");
                continue;
            }

            var batch = new List<RedisKey>(256);
            await foreach (var key in server.KeysAsync(pattern: pattern).WithCancellation(ct))
            {
                batch.Add(key);
                if (batch.Count >= 256)
                {
                    await DeleteBatchByHashSlotAsync(db, batch);
                    batch.Clear();
                }
            }

            if (batch.Count > 0)
            {
                await DeleteBatchByHashSlotAsync(db, batch);
            }
        }

        if (disconnectedPrimaries.Count > 0)
        {
            var endpointsList = string.Join(", ", disconnectedPrimaries);
            _logger.LogError(
                "Incomplete Redis prefix invalidation for {Prefix}: disconnected primary endpoint(s): {Endpoints}",
                qualifiedPrefix,
                endpointsList
            );
            throw new InvalidOperationException(
                $"Incomplete Redis cache invalidation for prefix '{qualifiedPrefix}': primary endpoint(s) disconnected ({endpointsList})."
            );
        }

        _logger.LogDebug("Redis cache cleared prefix: {Prefix}", qualifiedPrefix);
    }

    private async Task DeleteBatchByHashSlotAsync(IDatabase db, List<RedisKey> keys)
    {
        if (keys.Count == 1)
        {
            await db.KeyDeleteAsync(keys[0]);
            return;
        }

        foreach (var slotGroup in keys.GroupBy(k => _connectionMultiplexer.GetHashSlot(k)))
        {
            var slotKeys = slotGroup.ToArray();
            if (slotKeys.Length == 1)
            {
                await db.KeyDeleteAsync(slotKeys[0]);
            }
            else
            {
                await db.KeyDeleteAsync(slotKeys);
            }
        }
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
