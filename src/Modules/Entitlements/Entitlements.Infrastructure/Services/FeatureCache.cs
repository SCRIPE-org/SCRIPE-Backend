using System.Collections.Concurrent;
using Core.Application.Abstractions;
using Entitlements.Application.Abstractions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Monotonic invalidation stamp captured before DB reads so stale loads never overwrite newer evictions.
/// </summary>
/// <param name="GlobalVersion">Global invalidation counter incremented by <c>InvalidateAll</c>.</param>
/// <param name="TenantVersion">Per-tenant invalidation counter incremented by <c>InvalidateTenant</c>.</param>
public readonly record struct FeatureCacheVersion(long GlobalVersion, long TenantVersion);

/// <summary>
/// In-memory cache for tenant feature resolutions.
///
/// Cache lifecycle:
///   - PRIMED on first request for a tenant's features
///   - INVALIDATED on edition change, override change, or subscription change
///   - AUTO-EXPIRES after 10 minutes (sliding) / 30 minutes (absolute)
///   - CACHE MISS resolves from DB via FeatureChecker
///
/// Follows the same pattern as AdminPermissionCache.
/// </summary>
public sealed class FeatureCache : IFeatureCache
{
    private readonly IMemoryCache _cache;
    private readonly ILogger<FeatureCache> _logger;

    // Global eviction token — cancelling this evicts ALL cache entries
    private CancellationTokenSource _globalEvictionSource = new();
    private readonly object _evictionLock = new();
    private long _globalVersion;
    private readonly ConcurrentDictionary<Guid, long> _tenantVersions = new();
    private readonly SemaphoreSlim[] _subscriptionLocks = Enumerable
        .Range(0, 64)
        .Select(_ => new SemaphoreSlim(1, 1))
        .ToArray();

    private sealed record CachedSubscriptionStatus(TenantSubscriptionInfo? Info);

    // Cache key: stores resolved feature values per tenant
    private static string TenantFeaturesKey(Guid tenantId) => $"tenant:{tenantId}:features";

    private static string TenantSubscriptionStatusKey(Guid tenantId) =>
        $"tenant:{tenantId}:subscription-status";

    public FeatureCache(IMemoryCache cache, ILogger<FeatureCache> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    private MemoryCacheEntryOptions CreateCacheOptionsUnsafe()
    {
        var options = new MemoryCacheEntryOptions
        {
            SlidingExpiration = TimeSpan.FromMinutes(10),
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30),
        };

        options.AddExpirationToken(new CancellationChangeToken(_globalEvictionSource.Token));
        return options;
    }

    /// <summary>
    /// Captures the current global and per-tenant invalidation generation before reading from the database.
    /// </summary>
    public FeatureCacheVersion CaptureVersion(Guid tenantId) =>
        new(
            Interlocked.Read(ref _globalVersion),
            _tenantVersions.TryGetValue(tenantId, out var tenantVersion) ? tenantVersion : 0L
        );

    /// <summary>
    /// Try to get cached resolved features for a tenant.
    /// Returns null on cache miss.
    /// </summary>
    public Dictionary<string, string>? Get(Guid tenantId)
    {
        if (
            _cache.TryGetValue(TenantFeaturesKey(tenantId), out Dictionary<string, string>? cached)
            && cached != null
        )
            return cached;

        return null;
    }

    /// <summary>
    /// Cache resolved feature values for a tenant.
    /// Key = feature name, Value = resolved string value.
    /// </summary>
    public void Set(Guid tenantId, Dictionary<string, string> resolvedFeatures)
    {
        lock (_evictionLock)
        {
            _cache.Set(TenantFeaturesKey(tenantId), resolvedFeatures, CreateCacheOptionsUnsafe());
        }

        _logger.LogDebug(
            "Cached {Count} resolved features for tenant {TenantId}",
            resolvedFeatures.Count,
            tenantId
        );
    }

    /// <summary>
    /// Atomically caches resolved features only if no global or per-tenant invalidation
    /// happened after <paramref name="expectedVersion"/> was captured.
    /// </summary>
    public bool TrySetIfUnchanged(
        Guid tenantId,
        Dictionary<string, string> resolvedFeatures,
        FeatureCacheVersion expectedVersion
    )
    {
        lock (_evictionLock)
        {
            if (CaptureVersion(tenantId) != expectedVersion)
                return false;

            _cache.Set(TenantFeaturesKey(tenantId), resolvedFeatures, CreateCacheOptionsUnsafe());
        }

        _logger.LogDebug(
            "Cached {Count} resolved features for tenant {TenantId}",
            resolvedFeatures.Count,
            tenantId
        );
        return true;
    }

    /// <summary>
    /// Returns the striped single-flight lock protecting subscription status resolution for a tenant.
    /// </summary>
    public SemaphoreSlim GetSubscriptionLock(Guid tenantId) =>
        _subscriptionLocks[(tenantId.GetHashCode() & 0x7FFF_FFFF) % _subscriptionLocks.Length];

    /// <summary>
    /// Attempts to retrieve the cached subscription status for <paramref name="tenantId"/>.
    /// Returns <see langword="true"/> even when the tenant has a cached null (no subscription).
    /// </summary>
    public bool TryGetSubscriptionStatus(Guid tenantId, out TenantSubscriptionInfo? info)
    {
        if (
            _cache.TryGetValue(
                TenantSubscriptionStatusKey(tenantId),
                out CachedSubscriptionStatus? entry
            )
            && entry is not null
        )
        {
            info = entry.Info;
            return true;
        }

        info = null;
        return false;
    }

    /// <summary>
    /// Atomically caches subscription status only if no invalidation occurred after
    /// <paramref name="expectedVersion"/> was captured.
    /// </summary>
    public bool TrySetSubscriptionStatusIfUnchanged(
        Guid tenantId,
        TenantSubscriptionInfo? info,
        FeatureCacheVersion expectedVersion
    )
    {
        lock (_evictionLock)
        {
            if (CaptureVersion(tenantId) != expectedVersion)
                return false;

            _cache.Set(
                TenantSubscriptionStatusKey(tenantId),
                new CachedSubscriptionStatus(info),
                CreateCacheOptionsUnsafe()
            );
        }

        return true;
    }

    /// <summary>Invalidate cache for a specific tenant.</summary>
    public void InvalidateTenant(Guid tenantId)
    {
        lock (_evictionLock)
        {
            _tenantVersions.AddOrUpdate(tenantId, 1L, static (_, v) => v + 1);
            _cache.Remove(TenantFeaturesKey(tenantId));
            _cache.Remove(TenantSubscriptionStatusKey(tenantId));
        }

        _logger.LogDebug("Invalidated feature cache for tenant {TenantId}", tenantId);
    }

    /// <summary>Invalidate ALL tenant feature caches (e.g. when an edition is changed).</summary>
    public void InvalidateAll()
    {
        lock (_evictionLock)
        {
            Interlocked.Increment(ref _globalVersion);
            _globalEvictionSource.Cancel();
            _globalEvictionSource.Dispose();
            _globalEvictionSource = new CancellationTokenSource();
        }

        _logger.LogInformation("Invalidated ALL tenant feature cache entries");
    }
}
