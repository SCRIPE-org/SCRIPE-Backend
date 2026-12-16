using System.Threading.RateLimiting;
using API.Extensions;

namespace API.Security;

/// <summary>
/// Evaluates per-cookie token burst limits before the shared NAT-IP aggregate ceiling (<c>F-BE-ARCH-04</c>).
/// Running token checks first prevents a single spamming cookie behind a corporate NAT from consuming
/// shared NAT permits, and checking both limiters directly in <see cref="AttemptAcquireCore"/> avoids
/// forcing <c>RateLimitingMiddleware</c> to dispose and double-consume global permits on permitted requests.
/// Tracks <see cref="IdleDuration"/> independently of distributed store lifetimes so inactive partitions
/// can be evicted cleanly without resetting distributed rate-limit counters.
/// </summary>
public sealed class CookieRefreshRateLimiter : RateLimiter
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);
    private readonly DistributedStoreRateLimiter _tokenLimiter;
    private readonly DistributedStoreRateLimiter _natLimiter;
    private readonly TimeProvider _timeProvider;
    private long _lastActivityTimestamp;

    /// <summary>
    /// Initializes a new instance of the <see cref="CookieRefreshRateLimiter"/> class.
    /// </summary>
    public CookieRefreshRateLimiter(
        IRateLimitCounterStore store,
        string clientIp,
        string tokenHash,
        int perTokenLimit,
        int natLimit,
        TimeProvider? timeProvider = null
    )
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
        _lastActivityTimestamp = _timeProvider.GetTimestamp();
        _tokenLimiter = new DistributedStoreRateLimiter(
            store,
            $"token-refresh:tok:{clientIp}:{tokenHash}",
            perTokenLimit,
            Window,
            slidingWindow: true,
            _timeProvider
        );
        _natLimiter = new DistributedStoreRateLimiter(
            store,
            $"token-refresh:nat:{clientIp}",
            natLimit,
            Window,
            slidingWindow: true,
            _timeProvider
        );
    }

    /// <inheritdoc />
    public override TimeSpan? IdleDuration =>
        _timeProvider.GetElapsedTime(Interlocked.Read(ref _lastActivityTimestamp));

    /// <inheritdoc />
    public override RateLimiterStatistics? GetStatistics() => null;

    /// <inheritdoc />
    protected override RateLimitLease AttemptAcquireCore(int permitCount)
    {
        TouchActivity();
        var tokenLease = _tokenLimiter.AttemptAcquire(permitCount);
        if (!tokenLease.IsAcquired)
        {
            return tokenLease;
        }

        var natLease = _natLimiter.AttemptAcquire(permitCount);
        if (!natLease.IsAcquired)
        {
            tokenLease.Dispose();
            return natLease;
        }

        return new CompositeLease(tokenLease, natLease);
    }

    protected override async ValueTask<RateLimitLease> AcquireAsyncCore(
        int permitCount,
        CancellationToken cancellationToken
    )
    {
        TouchActivity();
        var tokenLease = await _tokenLimiter.AcquireAsync(permitCount, cancellationToken);
        if (!tokenLease.IsAcquired)
        {
            return tokenLease;
        }

        var natLease = await _natLimiter.AcquireAsync(permitCount, cancellationToken);
        if (!natLease.IsAcquired)
        {
            tokenLease.Dispose();
            return natLease;
        }

        return new CompositeLease(tokenLease, natLease);
    }

    private void TouchActivity() =>
        Interlocked.Exchange(ref _lastActivityTimestamp, _timeProvider.GetTimestamp());

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tokenLimiter.Dispose();
            _natLimiter.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed class CompositeLease(RateLimitLease first, RateLimitLease second)
        : RateLimitLease
    {
        public override bool IsAcquired => true;

        public override IEnumerable<string> MetadataNames => second.MetadataNames;

        public override bool TryGetMetadata(string metadataName, out object? metadata) =>
            second.TryGetMetadata(metadataName, out metadata)
            || first.TryGetMetadata(metadataName, out metadata);

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                second.Dispose();
                first.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
