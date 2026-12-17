using System.Collections.Concurrent;

namespace API.Security;

/// <summary>
/// Result of evaluating a single rate-limit counter acquisition against an <see cref="IRateLimitCounterStore"/>.
/// </summary>
/// <param name="IsAcquired">True when the request is within the configured permit limit.</param>
/// <param name="RetryAfter">Optional retry delay metadata emitted on HTTP 429 rejections.</param>
public readonly record struct RateLimitCounterResult(bool IsAcquired, TimeSpan? RetryAfter);

/// <summary>
/// Distributed or process-local rate-limit counter store backing ASP.NET Core <see cref="System.Threading.RateLimiting.RateLimiter"/> partitions.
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
/// Uses an exact timestamp queue for sliding windows so permits expire deterministically after <c>window</c>.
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
                var timestamps = bucket.Timestamps ??= new Queue<long>();
                var cutoffMs = nowMs - windowMs;
                while (timestamps.Count > 0 && timestamps.Peek() <= cutoffMs)
                {
                    timestamps.Dequeue();
                }

                if (timestamps.Count >= limit)
                {
                    var oldestMs = timestamps.Peek();
                    var retryMs = Math.Clamp(oldestMs + windowMs - nowMs, 1000L, windowMs);
                    result = new RateLimitCounterResult(false, TimeSpan.FromMilliseconds(retryMs));
                }
                else
                {
                    timestamps.Enqueue(nowMs);
                    result = new RateLimitCounterResult(true, null);
                }
            }
            else
            {
                if (bucket.CurrentBucketId != bucketId)
                {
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
        {
            return;
        }

        var staleThresholdMs = Math.Max(windowMs * 3, 120_000L);
        foreach (var pair in _buckets)
        {
            bool stale;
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
        public int CurrentCount { get; set; }
        public long LastSeenMs { get; set; }
        public Queue<long>? Timestamps { get; set; }
    }
}
