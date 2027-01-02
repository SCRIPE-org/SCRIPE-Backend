using System.Collections.Concurrent;

namespace Core.Infrastructure.Outbox;

/// <summary>
/// Tracks exponential backoff eligibility per outbox message ID across processing ticks without requiring
/// additional columns or EF migrations on <c>OutboxMessages</c>.
/// </summary>
public sealed class OutboxRetryScheduleTracker
{
    internal const int DefaultMaxTrackedEntries = 10_000;

    private readonly ConcurrentDictionary<Guid, DateTime> _nextEligibleUtcByMessage = new();
    private readonly TimeSpan _baseDelay;
    private readonly TimeSpan _maxDelay;
    private readonly double _maxJitterRatio;
    private readonly int _maxTrackedEntries;

    /// <summary>
    /// Initializes an outbox retry schedule tracker with bounded exponential backoff.
    /// </summary>
    public OutboxRetryScheduleTracker(
        TimeSpan? baseDelay = null,
        TimeSpan? maxDelay = null,
        double maxJitterRatio = 0.2d,
        int maxTrackedEntries = DefaultMaxTrackedEntries
    )
    {
        var resolvedBase = baseDelay ?? TimeSpan.FromSeconds(15);
        var resolvedMax = maxDelay ?? TimeSpan.FromMinutes(30);

        _baseDelay = resolvedBase < TimeSpan.Zero ? TimeSpan.Zero : resolvedBase;
        _maxDelay = resolvedMax < _baseDelay ? _baseDelay : resolvedMax;
        _maxJitterRatio = Math.Clamp(maxJitterRatio, 0d, 1d);
        _maxTrackedEntries = Math.Max(1, maxTrackedEntries);
    }

    internal int TrackedCount => _nextEligibleUtcByMessage.Count;

    /// <summary>
    /// Computes bounded exponential backoff delay for a 1-based <paramref name="retryCount"/> with
    /// optional normalized jitter sample in <c>[0, 1]</c>.
    /// </summary>
    public static TimeSpan ComputeBackoffDelay(
        int retryCount,
        TimeSpan baseDelay,
        TimeSpan maxDelay,
        double maxJitterRatio = 0d,
        double jitterSample = 0d
    )
    {
        if (baseDelay <= TimeSpan.Zero || retryCount <= 0)
        {
            return TimeSpan.Zero;
        }

        var clampedMax = maxDelay < baseDelay ? baseDelay : maxDelay;
        var exponent = Math.Clamp(retryCount - 1, 0, 10);
        var multiplier = Math.Pow(2d, exponent);
        var rawTicks = baseDelay.Ticks * multiplier;
        var boundedTicks = rawTicks >= clampedMax.Ticks ? clampedMax.Ticks : (long)rawTicks;

        var clampedRatio = Math.Clamp(maxJitterRatio, 0d, 1d);
        var clampedSample = Math.Clamp(jitterSample, 0d, 1d);
        var jitterTicks = (long)(boundedTicks * clampedRatio * clampedSample);
        var totalTicks = Math.Min(clampedMax.Ticks, boundedTicks + jitterTicks);
        return TimeSpan.FromTicks(totalTicks);
    }

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="messageId"/> is immediately eligible for retry at
    /// <paramref name="utcNow"/>.
    /// </summary>
    public bool IsDue(Guid messageId, DateTime utcNow)
    {
        if (_baseDelay <= TimeSpan.Zero)
        {
            return true;
        }

        return !_nextEligibleUtcByMessage.TryGetValue(messageId, out var nextUtc)
            || utcNow >= nextUtc;
    }

    /// <summary>
    /// Records a retryable delivery failure and schedules the next eligible attempt timestamp.
    /// </summary>
    public TimeSpan RecordFailure(Guid messageId, int retryCount, DateTime utcNow)
    {
        if (_baseDelay <= TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        var jitterSample = Random.Shared.NextDouble();
        var delay = ComputeBackoffDelay(
            retryCount,
            _baseDelay,
            _maxDelay,
            _maxJitterRatio,
            jitterSample
        );

        if (
            !_nextEligibleUtcByMessage.ContainsKey(messageId)
            && _nextEligibleUtcByMessage.Count >= _maxTrackedEntries
        )
        {
            PruneStaleEntries(utcNow);
        }

        _nextEligibleUtcByMessage[messageId] = utcNow.Add(delay);
        return delay;
    }

    private void PruneStaleEntries(DateTime utcNow)
    {
        foreach (var pair in _nextEligibleUtcByMessage)
        {
            if (utcNow >= pair.Value)
            {
                _nextEligibleUtcByMessage.TryRemove(pair.Key, out _);
            }
        }

        if (_nextEligibleUtcByMessage.Count < _maxTrackedEntries)
        {
            return;
        }

        var overflow = _nextEligibleUtcByMessage.Count - _maxTrackedEntries + 1;
        foreach (
            var oldest in _nextEligibleUtcByMessage
                .OrderBy(static kvp => kvp.Value)
                .Take(overflow)
                .Select(static kvp => kvp.Key)
                .ToArray()
        )
        {
            _nextEligibleUtcByMessage.TryRemove(oldest, out _);
        }
    }

    /// <summary>
    /// Clears tracked retry timing when a message succeeds or reaches dead-letter state.
    /// </summary>
    public void Clear(Guid messageId) => _nextEligibleUtcByMessage.TryRemove(messageId, out _);
}
