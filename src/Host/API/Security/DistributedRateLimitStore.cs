using System.Collections.Concurrent;
using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace API.Security;

/// <summary>
/// Result of evaluating a single rate-limit counter acquisition against an <see cref="IRateLimitCounterStore"/>.
/// </summary>
/// <param name="IsAcquired">True when the request is within the configured permit limit.</param>
/// <param name="RetryAfter">Optional retry delay metadata emitted on HTTP 429 rejections.</param>
public readonly record struct RateLimitCounterResult(bool IsAcquired, TimeSpan? RetryAfter);

/// <summary>
/// Distributed or process-local rate-limit counter store backing ASP.NET Core <see cref="RateLimiter"/> partitions.
/// </summary>
public interface IRateLimitCounterStore
{
    /// <summary>
    /// Synchronously evaluates and increments the counter for <paramref name="key"/>.
    /// </summary>
    RateLimitCounterResult TryAcquire(
        string key,
        TimeSpan window,
        int permitLimit,
        bool slidingWindow
    );

    /// <summary>
    /// Asynchronously evaluates and increments the counter for <paramref name="key"/>.
    /// </summary>
    ValueTask<RateLimitCounterResult> TryAcquireAsync(
        string key,
        TimeSpan window,
        int permitLimit,
        bool slidingWindow,
        CancellationToken cancellationToken = default
    );
}

/// <summary>
/// Process-local thread-safe <see cref="IRateLimitCounterStore"/> used in Development/Testing
/// (and shareable across multiple test host instances to verify multi-replica counter semantics).
/// </summary>
public sealed class InMemoryRateLimitCounterStore : IRateLimitCounterStore
{
    private readonly ConcurrentDictionary<string, CounterBucket> _buckets = new(
        StringComparer.Ordinal
    );
    private readonly TimeProvider _timeProvider;
    private int _operationCounter;

    /// <summary>
    /// Initializes a new instance of the <see cref="InMemoryRateLimitCounterStore"/> class.
    /// </summary>
    public InMemoryRateLimitCounterStore(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public RateLimitCounterResult TryAcquire(
        string key,
        TimeSpan window,
        int permitLimit,
        bool slidingWindow
    )
    {
        var windowMs = Math.Max(1L, (long)window.TotalMilliseconds);
        var limit = Math.Max(1, permitLimit);
        var nowMs = _timeProvider.GetUtcNow().ToUnixTimeMilliseconds();
        var bucketId = nowMs / windowMs;
        var elapsedMs = nowMs - (bucketId * windowMs);

        var bucket = _buckets.GetOrAdd(key, _ => new CounterBucket());
        RateLimitCounterResult result;

        lock (bucket)
        {
            bucket.LastSeenMs = nowMs;

            if (slidingWindow)
            {
                if (bucket.CurrentBucketId == bucketId - 1)
                {
                    bucket.PreviousCount = bucket.CurrentCount;
                    bucket.CurrentCount = 0;
                    bucket.CurrentBucketId = bucketId;
                }
                else if (bucket.CurrentBucketId != bucketId)
                {
                    bucket.PreviousCount = 0;
                    bucket.CurrentCount = 0;
                    bucket.CurrentBucketId = bucketId;
                }

                var weight = Math.Max(0d, (double)(windowMs - elapsedMs) / windowMs);
                var estimated = (bucket.PreviousCount * weight) + bucket.CurrentCount;
                if (estimated + 1d > limit)
                {
                    var retryMs = Math.Max(1000L, windowMs - elapsedMs);
                    result = new RateLimitCounterResult(false, TimeSpan.FromMilliseconds(retryMs));
                }
                else
                {
                    bucket.CurrentCount++;
                    result = new RateLimitCounterResult(true, null);
                }
            }
            else
            {
                if (bucket.CurrentBucketId != bucketId)
                {
                    bucket.PreviousCount = 0;
                    bucket.CurrentCount = 0;
                    bucket.CurrentBucketId = bucketId;
                }

                if (bucket.CurrentCount >= limit)
                {
                    var retryMs = Math.Max(1000L, windowMs - elapsedMs);
                    result = new RateLimitCounterResult(false, TimeSpan.FromMilliseconds(retryMs));
                }
                else
                {
                    bucket.CurrentCount++;
                    result = new RateLimitCounterResult(true, null);
                }
            }
        }

        PruneIfNeeded(nowMs, windowMs);
        return result;
    }

    /// <inheritdoc />
    public ValueTask<RateLimitCounterResult> TryAcquireAsync(
        string key,
        TimeSpan window,
        int permitLimit,
        bool slidingWindow,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(TryAcquire(key, window, permitLimit, slidingWindow));
    }

    private void PruneIfNeeded(long nowMs, long windowMs)
    {
        if (Interlocked.Increment(ref _operationCounter) % 512 != 0 && _buckets.Count < 4096)
            return;

        var staleThresholdMs = Math.Max(windowMs * 3, 120_000L);
        foreach (var pair in _buckets)
        {
            var stale = false;
            lock (pair.Value)
            {
                stale = nowMs - pair.Value.LastSeenMs > staleThresholdMs;
            }

            if (stale)
            {
                _buckets.TryRemove(pair.Key, out _);
            }
        }
    }

    private sealed class CounterBucket
    {
        public long CurrentBucketId { get; set; } = -1;
        public int PreviousCount { get; set; }
        public int CurrentCount { get; set; }
        public long LastSeenMs { get; set; }
    }
}

/// <summary>
/// Atomic Redis-backed <see cref="IRateLimitCounterStore"/> using Lua scripts (<c>INCR</c> + <c>PEXPIRE</c>)
/// so all application replicas enforce a single shared rate-limit ceiling.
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
        local windowMs = tonumber(ARGV[1])
        local limit = tonumber(ARGV[2])
        local elapsedMs = tonumber(ARGV[3])
        local prevCount = tonumber(redis.call('GET', KEYS[2]) or '0')
        local currCount = tonumber(redis.call('GET', KEYS[1]) or '0')
        local weight = (windowMs - elapsedMs) / windowMs
        if weight < 0 then weight = 0 end
        local estimated = (prevCount * weight) + currCount
        if (estimated + 1) > limit then
          local retryMs = math.max(1000, math.ceil(windowMs - elapsedMs))
          return {0, retryMs}
        end
        local nextVal = redis.call('INCR', KEYS[1])
        if nextVal == 1 then
          redis.call('PEXPIRE', KEYS[1], windowMs * 2)
        end
        return {1, 0}
        """;

    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<RedisRateLimitCounterStore> _logger;
    private readonly bool _failClosedOnError;
    private readonly TimeProvider _timeProvider;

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
        var elapsedMs = nowMs - (bucketId * windowMs);

        try
        {
            var db = _redis.GetDatabase();
            RedisResult rawResult;

            if (slidingWindow)
            {
                var currKey = (RedisKey)
                    $"{KeyPrefix}{key}:{bucketId.ToString(CultureInfo.InvariantCulture)}";
                var prevKey = (RedisKey)
                    $"{KeyPrefix}{key}:{(bucketId - 1).ToString(CultureInfo.InvariantCulture)}";
                rawResult = await db.ScriptEvaluateAsync(
                    SlidingWindowLua,
                    [currKey, prevKey],
                    [windowMs, limit, elapsedMs]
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
                    return new RateLimitCounterResult(true, null);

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
/// <see cref="RateLimiter"/> adapter delegating partition lease checks to an <see cref="IRateLimitCounterStore"/>.
/// </summary>
internal sealed class DistributedStoreRateLimiter : RateLimiter
{
    private readonly IRateLimitCounterStore _store;
    private readonly string _partitionKey;
    private readonly int _permitLimit;
    private readonly TimeSpan _window;
    private readonly bool _slidingWindow;

    public DistributedStoreRateLimiter(
        IRateLimitCounterStore store,
        string partitionKey,
        int permitLimit,
        TimeSpan window,
        bool slidingWindow
    )
    {
        _store = store;
        _partitionKey = partitionKey;
        _permitLimit = Math.Max(1, permitLimit);
        _window = window;
        _slidingWindow = slidingWindow;
    }

    public override TimeSpan? IdleDuration => null;

    public override RateLimiterStatistics? GetStatistics() => null;

    protected override RateLimitLease AttemptAcquireCore(int permitCount)
    {
        if (permitCount == 0)
            return new DistributedRateLimitLease(true, null);

        var outcome = _store.TryAcquire(_partitionKey, _window, _permitLimit, _slidingWindow);
        return new DistributedRateLimitLease(outcome.IsAcquired, outcome.RetryAfter);
    }

    protected override async ValueTask<RateLimitLease> AcquireAsyncCore(
        int permitCount,
        CancellationToken cancellationToken
    )
    {
        if (permitCount == 0)
            return new DistributedRateLimitLease(true, null);

        var outcome = await _store.TryAcquireAsync(
            _partitionKey,
            _window,
            _permitLimit,
            _slidingWindow,
            cancellationToken
        );
        return new DistributedRateLimitLease(outcome.IsAcquired, outcome.RetryAfter);
    }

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
