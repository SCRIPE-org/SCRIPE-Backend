using System.Threading.RateLimiting;
using API.Extensions;

namespace API.Security;

/// <summary>
/// Evaluates per-cookie token burst limits before the shared NAT-IP aggregate ceiling (<c>F-BE-ARCH-04</c>).
/// Running token checks first prevents a single spamming cookie behind a corporate NAT from consuming
/// shared NAT permits, and deferring acquisition to <see cref="AcquireAsyncCore"/> avoids double-counting
/// NAT slots when <c>AttemptAcquire</c> fails and middleware falls back to <c>AcquireAsync</c>.
/// </summary>
internal sealed class CookieRefreshRateLimiter : RateLimiter
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);
    private readonly DistributedStoreRateLimiter _tokenLimiter;
    private readonly DistributedStoreRateLimiter _natLimiter;

    public CookieRefreshRateLimiter(
        IRateLimitCounterStore store,
        string clientIp,
        string tokenHash,
        int perTokenLimit,
        int natLimit
    )
    {
        _tokenLimiter = new DistributedStoreRateLimiter(
            store,
            $"token-refresh:tok:{clientIp}:{tokenHash}",
            perTokenLimit,
            Window,
            slidingWindow: true
        );
        _natLimiter = new DistributedStoreRateLimiter(
            store,
            $"token-refresh:nat:{clientIp}",
            natLimit,
            Window,
            slidingWindow: true
        );
    }

    public override TimeSpan? IdleDuration => null;

    public override RateLimiterStatistics? GetStatistics() => null;

    protected override RateLimitLease AttemptAcquireCore(int permitCount) =>
        FailedProbeLease.Instance;

    protected override async ValueTask<RateLimitLease> AcquireAsyncCore(
        int permitCount,
        CancellationToken cancellationToken
    )
    {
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

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tokenLimiter.Dispose();
            _natLimiter.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed class FailedProbeLease : RateLimitLease
    {
        internal static readonly FailedProbeLease Instance = new();

        public override bool IsAcquired => false;

        public override IEnumerable<string> MetadataNames => [];

        public override bool TryGetMetadata(string metadataName, out object? metadata)
        {
            metadata = null;
            return false;
        }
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
