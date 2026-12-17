using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace API.Security;

/// <summary>
/// Atomic Redis-backed <see cref="IRateLimitCounterStore"/> using Lua scripts (<c>INCR</c> + <c>PEXPIRE</c>
/// for fixed windows, sorted-set timestamps for exact sliding windows) so all replicas enforce a single ceiling.
/// </summary>
public sealed class RedisRateLimitCounterStore : IRateLimitCounterStore
{
    private const string KeyPrefix = "rl:";

    private const string FixedWindowLua = """
        local current = tonumber(redis.call('GET', KEYS[1]) or '0')
        local limit = tonumber(ARGV[2])
        if current >= limit then
          local ttl = redis.call('PTTL', KEYS[1])
          if ttl < 0 then ttl = tonumber(ARGV[1]) end
          return {0, ttl}
        end
        local nextVal = redis.call('INCR', KEYS[1])
        if nextVal == 1 then
          redis.call('PEXPIRE', KEYS[1], ARGV[1])
        else
          local ttl = redis.call('PTTL', KEYS[1])
          if ttl < 0 then
            redis.call('PEXPIRE', KEYS[1], ARGV[1])
          end
        end
        return {1, 0}
        """;

    private const string SlidingWindowLua = """
        local key = KEYS[1]
        local nowMs = tonumber(ARGV[1])
        local windowMs = tonumber(ARGV[2])
        local limit = tonumber(ARGV[3])
        local member = ARGV[4]
        local cutoff = nowMs - windowMs
        redis.call('ZREMRANGEBYSCORE', key, '-inf', cutoff)
        local current = redis.call('ZCARD', key)
        if current >= limit then
          local oldest = redis.call('ZRANGE', key, 0, 0, 'WITHSCORES')
          local retryMs = windowMs
          if oldest[2] then
            local rem = math.ceil(tonumber(oldest[2]) + windowMs - nowMs)
            if rem > windowMs then rem = windowMs end
            retryMs = math.max(1000, rem)
          end
          return {0, retryMs}
        end
        redis.call('ZADD', key, nowMs, member)
        redis.call('PEXPIRE', key, windowMs)
        return {1, 0}
        """;

    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<RedisRateLimitCounterStore> _logger;
    private readonly bool _failClosedOnError;
    private readonly TimeProvider _timeProvider;
    private long _memberSequence;

    /// <summary>
    /// Initializes a new instance of the <see cref="RedisRateLimitCounterStore"/> class.
    /// </summary>
    public RedisRateLimitCounterStore(
        IConnectionMultiplexer redis,
        ILogger<RedisRateLimitCounterStore> logger,
        bool failClosedOnError = true,
        TimeProvider? timeProvider = null
    )
    {
        _redis = redis;
        _logger = logger;
        _failClosedOnError = failClosedOnError;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public RateLimitCounterResult TryAcquire(
        string key,
        TimeSpan window,
        int permitLimit,
        bool slidingWindow
    ) => TryAcquireAsync(key, window, permitLimit, slidingWindow).AsTask().GetAwaiter().GetResult();

    /// <inheritdoc />
    public async ValueTask<RateLimitCounterResult> TryAcquireAsync(
        string key,
        TimeSpan window,
        int permitLimit,
        bool slidingWindow,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var windowMs = Math.Max(1L, (long)window.TotalMilliseconds);
        var limit = Math.Max(1, permitLimit);
        var nowMs = _timeProvider.GetUtcNow().ToUnixTimeMilliseconds();
        var bucketId = nowMs / windowMs;

        try
        {
            var db = _redis.GetDatabase();
            RedisResult rawResult;

            if (slidingWindow)
            {
                var slidingKey = (RedisKey)$"{KeyPrefix}sw:{key}";
                var seq = Interlocked.Increment(ref _memberSequence);
                var member =
                    $"{nowMs.ToString(CultureInfo.InvariantCulture)}:{seq.ToString(CultureInfo.InvariantCulture)}";
                rawResult = await db.ScriptEvaluateAsync(
                    SlidingWindowLua,
                    [slidingKey],
                    [nowMs, windowMs, limit, member]
                );
            }
            else
            {
                var fixedKey = (RedisKey)
                    $"{KeyPrefix}{key}:{bucketId.ToString(CultureInfo.InvariantCulture)}";
                rawResult = await db.ScriptEvaluateAsync(
                    FixedWindowLua,
                    [fixedKey],
                    [windowMs, limit]
                );
            }

            if (rawResult.Resp2Type == ResultType.Array)
            {
                var items = (RedisResult[])rawResult!;
                var allowed = items.Length > 0 && (long)items[0] == 1L;
                if (allowed)
                {
                    return new RateLimitCounterResult(true, null);
                }

                var retryMs = items.Length > 1 ? Math.Max(1000L, (long)items[1]) : windowMs;
                return new RateLimitCounterResult(false, TimeSpan.FromMilliseconds(retryMs));
            }

            return HandleStoreFailure(
                key,
                new InvalidOperationException("Unexpected Redis Lua rate-limit result.")
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return HandleStoreFailure(key, ex);
        }
    }

    private RateLimitCounterResult HandleStoreFailure(string key, Exception ex)
    {
        _logger.LogError(
            ex,
            "Redis distributed rate-limit counter evaluation failed for partition {PartitionKey}. FailClosed={FailClosed}",
            key,
            _failClosedOnError
        );

        return _failClosedOnError
            ? new RateLimitCounterResult(false, TimeSpan.FromSeconds(30))
            : new RateLimitCounterResult(true, null);
    }
}

/// <summary>
/// <see cref="RateLimiter"/> adapter delegating partition lease checks to an <see cref="IRateLimitCounterStore"/>
/// while exposing <see cref="IdleDuration"/> so <see cref="PartitionedRateLimiter"/> can evict idle partition wrappers.
/// </summary>
internal sealed class DistributedStoreRateLimiter : RateLimiter
{
    private readonly IRateLimitCounterStore _store;
    private readonly string _partitionKey;
    private readonly int _permitLimit;
    private readonly TimeSpan _window;
    private readonly bool _slidingWindow;
    private readonly TimeProvider _timeProvider;
    private long _lastActivityTimestamp;

    public DistributedStoreRateLimiter(
        IRateLimitCounterStore store,
        string partitionKey,
        int permitLimit,
        TimeSpan window,
        bool slidingWindow,
        TimeProvider? timeProvider = null
    )
    {
        _store = store;
        _partitionKey = partitionKey;
        _permitLimit = Math.Max(1, permitLimit);
        _window = window;
        _slidingWindow = slidingWindow;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _lastActivityTimestamp = _timeProvider.GetTimestamp();
    }

    public override TimeSpan? IdleDuration =>
        _timeProvider.GetElapsedTime(Interlocked.Read(ref _lastActivityTimestamp));

    public override RateLimiterStatistics? GetStatistics() => null;

    protected override RateLimitLease AttemptAcquireCore(int permitCount)
    {
        TouchActivity();
        if (permitCount == 0)
        {
            return new DistributedRateLimitLease(true, null);
        }

        var outcome = _store.TryAcquire(_partitionKey, _window, _permitLimit, _slidingWindow);
        return new DistributedRateLimitLease(outcome.IsAcquired, outcome.RetryAfter);
    }

    protected override async ValueTask<RateLimitLease> AcquireAsyncCore(
        int permitCount,
        CancellationToken cancellationToken
    )
    {
        TouchActivity();
        if (permitCount == 0)
        {
            return new DistributedRateLimitLease(true, null);
        }

        var outcome = await _store.TryAcquireAsync(
            _partitionKey,
            _window,
            _permitLimit,
            _slidingWindow,
            cancellationToken
        );
        return new DistributedRateLimitLease(outcome.IsAcquired, outcome.RetryAfter);
    }

    private void TouchActivity() =>
        Interlocked.Exchange(ref _lastActivityTimestamp, _timeProvider.GetTimestamp());

    private sealed class DistributedRateLimitLease : RateLimitLease
    {
        private static readonly string[] RetryAfterMetadataNames = [MetadataName.RetryAfter.Name];
        private readonly bool _isAcquired;
        private readonly TimeSpan? _retryAfter;

        public DistributedRateLimitLease(bool isAcquired, TimeSpan? retryAfter)
        {
            _isAcquired = isAcquired;
            _retryAfter = retryAfter;
        }

        public override bool IsAcquired => _isAcquired;

        public override IEnumerable<string> MetadataNames =>
            _retryAfter.HasValue ? RetryAfterMetadataNames : Array.Empty<string>();

        public override bool TryGetMetadata(string metadataName, out object? metadata)
        {
            if (
                _retryAfter.HasValue
                && string.Equals(
                    metadataName,
                    MetadataName.RetryAfter.Name,
                    StringComparison.Ordinal
                )
            )
            {
                metadata = _retryAfter.Value;
                return true;
            }

            metadata = null;
            return false;
        }
    }
}
