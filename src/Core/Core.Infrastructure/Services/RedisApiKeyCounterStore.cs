using System.Globalization;
using Core.Application.Abstractions;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Core.Infrastructure.Services;

/// <summary>
/// Atomic Redis-backed <see cref="IApiKeyCounterStore"/> using Lua scripts and raw Redis STRING
/// operations so multiple API replicas enforce one shared per-minute protective budget, rolling
/// monthly quota ceiling, and consistent telemetry counters (never mixing <c>IDistributedCache</c>
/// hash reads with raw Lua counters).
/// Uses a bounded 256-stripe lock pool and fails closed with
/// <see cref="ApiKeyCounterUnavailableException"/> when Redis is unavailable and
/// <c>failClosedOnError</c> is enabled.
/// </summary>
public sealed class RedisApiKeyCounterStore : IApiKeyCounterStore
{
    private const int LockStripeCount = 256;
    private const string MaxInt64Text = "9223372036854775807";

    private const string FixedWindowIncrLua = """
        local raw = redis.call('GET', KEYS[1])
        if raw and (raw == ARGV[2] or (tonumber(raw) and tonumber(raw) >= tonumber(ARGV[2]))) then
          if redis.call('PTTL', KEYS[1]) < 0 then
            redis.call('PEXPIRE', KEYS[1], ARGV[1])
          end
          return ARGV[2]
        end
        local current = redis.call('INCR', KEYS[1])
        if current == 1 or redis.call('PTTL', KEYS[1]) < 0 then
          redis.call('PEXPIRE', KEYS[1], ARGV[1])
        end
        return current
        """;

    private const string IncrIfExistsLua = """
        local raw = redis.call('GET', KEYS[1])
        if not raw then
          return -1
        end
        if raw == ARGV[2] or (tonumber(raw) and tonumber(raw) >= tonumber(ARGV[2])) then
          if redis.call('PTTL', KEYS[1]) < 0 then
            redis.call('PEXPIRE', KEYS[1], ARGV[1])
          end
          return ARGV[2]
        end
        local current = redis.call('INCR', KEYS[1])
        if redis.call('PTTL', KEYS[1]) < 0 then
          redis.call('PEXPIRE', KEYS[1], ARGV[1])
        end
        return current
        """;

    private const string SeedNxAndIncrLua = """
        redis.call('SET', KEYS[1], ARGV[1], 'NX', 'PX', ARGV[2])
        local raw = redis.call('GET', KEYS[1])
        if raw and (raw == ARGV[3] or (tonumber(raw) and tonumber(raw) >= tonumber(ARGV[3]))) then
          if redis.call('PTTL', KEYS[1]) < 0 then
            redis.call('PEXPIRE', KEYS[1], ARGV[2])
          end
          return ARGV[3]
        end
        local current = redis.call('INCR', KEYS[1])
        if redis.call('PTTL', KEYS[1]) < 0 then
          redis.call('PEXPIRE', KEYS[1], ARGV[2])
        end
        return current
        """;

    private static readonly SemaphoreSlim[] InitLockStripes = Enumerable
        .Range(0, LockStripeCount)
        .Select(static _ => new SemaphoreSlim(1, 1))
        .ToArray();

    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<RedisApiKeyCounterStore> _logger;
    private readonly bool _failClosedOnError;
    private readonly string _keyPrefix;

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

    private static SemaphoreSlim GetStripe(string key) =>
        InitLockStripes[(StringComparer.Ordinal.GetHashCode(key) & int.MaxValue) % LockStripeCount];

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
                [ttlMs, MaxInt64Text]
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
            var fast = (long)
                await db.ScriptEvaluateAsync(IncrIfExistsLua, [redisKey], [ttlMs, MaxInt64Text]);
            if (fast >= 0)
            {
                return fast;
            }

            var keyLock = GetStripe(key);
            await keyLock.WaitAsync(ct);
            try
            {
                var recheck = (long)
                    await db.ScriptEvaluateAsync(
                        IncrIfExistsLua,
                        [redisKey],
                        [ttlMs, MaxInt64Text]
                    );
                if (recheck >= 0)
                {
                    return recheck;
                }

                var baseline = Math.Max(0L, await baselineFactory(ct));
                ct.ThrowIfCancellationRequested();
                var seeded = (long)
                    await db.ScriptEvaluateAsync(
                        SeedNxAndIncrLua,
                        [redisKey],
                        [baseline, ttlMs, MaxInt64Text]
                    );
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

    public async Task<long?> GetAsync(string key, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        try
        {
            var db = _redis.GetDatabase();
            var value = await db.StringGetAsync(Qualify(key));
            if (!value.HasValue)
            {
                return null;
            }

            return long.TryParse(
                value.ToString(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var parsed
            ) && parsed >= 0
                ? parsed
                : null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Read/telemetry failures fall back gracefully to authoritative DB counts instead of
            // returning HTTP 500 on stats endpoints or aborting background jobs.
            _logger.LogError(ex, "Redis API key counter read failure.");
            return null;
        }
    }

    public async Task RemoveAsync(string key, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        try
        {
            await _redis.GetDatabase().KeyDeleteAsync(Qualify(key));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            HandleStoreFailure(ex, "remove");
        }
    }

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
