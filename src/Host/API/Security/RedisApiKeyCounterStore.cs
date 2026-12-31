using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace API.Security;

/// <summary>
/// Atomic Redis-backed <see cref="IApiKeyCounterStore"/> using Lua scripts so multiple API
/// replicas enforce one shared per-minute protective budget and rolling monthly quota ceiling.
/// Fails closed with <see cref="ApiKeyCounterUnavailableException"/> when Redis is unavailable
/// and <c>failClosedOnError</c> is enabled (never silently falling back to unsafe local memory).
/// </summary>
public sealed class RedisApiKeyCounterStore : IApiKeyCounterStore
{
    private const string FixedWindowIncrLua = """
        local current = redis.call('INCR', KEYS[1])
        if current == 1 or redis.call('PTTL', KEYS[1]) < 0 then
          redis.call('PEXPIRE', KEYS[1], ARGV[1])
        end
        return current
        """;

    private const string IncrIfExistsLua = """
        if redis.call('EXISTS', KEYS[1]) == 1 then
          local current = redis.call('INCR', KEYS[1])
          if redis.call('PTTL', KEYS[1]) < 0 then
            redis.call('PEXPIRE', KEYS[1], ARGV[1])
          end
          return current
        end
        return -1
        """;

    private const string SeedNxAndIncrLua = """
        redis.call('SET', KEYS[1], ARGV[1], 'NX', 'PX', ARGV[2])
        local current = redis.call('INCR', KEYS[1])
        if redis.call('PTTL', KEYS[1]) < 0 then
          redis.call('PEXPIRE', KEYS[1], ARGV[2])
        end
        return current
        """;

    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<RedisApiKeyCounterStore> _logger;
    private readonly bool _failClosedOnError;
    private readonly string _keyPrefix;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _initLocks = new(
        StringComparer.Ordinal
    );

    public RedisApiKeyCounterStore(
        IConnectionMultiplexer redis,
        ILogger<RedisApiKeyCounterStore> logger,
        bool failClosedOnError = true,
        string keyPrefix = "app:"
    )
    {
        _redis = redis;
        _logger = logger;
        _failClosedOnError = failClosedOnError;
        _keyPrefix = keyPrefix;
    }

    private RedisKey Qualify(string key) =>
        string.IsNullOrEmpty(_keyPrefix) ? key : $"{_keyPrefix}{key}";

    public async Task<long> IncrementFixedWindowAsync(
        string key,
        TimeSpan ttl,
        CancellationToken ct = default
    )
    {
        ct.ThrowIfCancellationRequested();
        var ttlMs = Math.Max(1L, (long)ttl.TotalMilliseconds);
        try
        {
            var db = _redis.GetDatabase();
            var result = await db.ScriptEvaluateAsync(
                FixedWindowIncrLua,
                [Qualify(key)],
                [ttlMs]
            );
            return (long)result;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return HandleStoreFailure(ex, "fixed-window");
        }
    }

    public async Task<long> IncrementMonthlyQuotaAsync(
        string key,
        TimeSpan ttl,
        Func<CancellationToken, Task<long>> baselineFactory,
        CancellationToken ct = default
    )
    {
        ct.ThrowIfCancellationRequested();
        var ttlMs = Math.Max(1L, (long)ttl.TotalMilliseconds);
        var redisKey = Qualify(key);

        try
        {
            var db = _redis.GetDatabase();
            var fast = (long)await db.ScriptEvaluateAsync(IncrIfExistsLua, [redisKey], [ttlMs]);
            if (fast >= 0)
            {
                return fast;
            }

            var keyLock = _initLocks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
            await keyLock.WaitAsync(ct);
            try
            {
                var recheck = (long)
                    await db.ScriptEvaluateAsync(IncrIfExistsLua, [redisKey], [ttlMs]);
                if (recheck >= 0)
                {
                    return recheck;
                }

                var baseline = Math.Max(0L, await baselineFactory(ct));
                ct.ThrowIfCancellationRequested();
                var seeded = (long)
                    await db.ScriptEvaluateAsync(SeedNxAndIncrLua, [redisKey], [baseline, ttlMs]);
                return seeded;
            }
            finally
            {
                keyLock.Release();
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return HandleStoreFailure(ex, "monthly-quota");
        }
    }

    public Task<long> IncrementMetricCounterAsync(
        string key,
        long baseline,
        TimeSpan? ttl = null,
        CancellationToken ct = default
    ) =>
        IncrementMonthlyQuotaAsync(
            key,
            ttl ?? TimeSpan.FromDays(30),
            _ => Task.FromResult(Math.Max(0L, baseline)),
            ct
        );

    public Task<long> IncrementMetricCounterAsync(
        string key,
        Func<CancellationToken, Task<long>> baselineFactory,
        TimeSpan? ttl = null,
        CancellationToken ct = default
    ) => IncrementMonthlyQuotaAsync(key, ttl ?? TimeSpan.FromDays(30), baselineFactory, ct);

    private long HandleStoreFailure(Exception ex, string counterKind)
    {
        // Never log raw counter keys or secret/header material.
        _logger.LogError(
            ex,
            "Redis API key {CounterKind} counter store failure. FailClosed={FailClosed}",
            counterKind,
            _failClosedOnError
        );

        if (_failClosedOnError)
        {
            throw new ApiKeyCounterUnavailableException(
                "API key rate-limit or quota counter store is unavailable.",
                ex
            );
        }

        return 1L;
    }
}
