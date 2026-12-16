using Core.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Service to check tenant hierarchy relationships using HierarchyPath.
/// Uses distributed <see cref="ICacheService"/> when available (safe across horizontal instances)
/// with local <see cref="IMemoryCache"/> fallback whenever Redis is unavailable or unconfigured.
/// </summary>
public class TenantHierarchyService : ITenantHierarchyService
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IMemoryCache _cache;
    private readonly IStaticNavigationCatalogInvalidator? _catalogInvalidator;
    private readonly ICacheService? _distributedCache;
    private readonly ILogger<TenantHierarchyService>? _logger;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan ActiveCheckCacheDuration = TimeSpan.FromSeconds(30);

    private sealed record CachedBoolEntry(bool Value);

    private sealed record CachedStringEntry(string? Value);

    private sealed record CachedGuidListEntry(IReadOnlyList<Guid> Values);

    private sealed record CachedNullableGuidEntry(Guid? Value);

    /// <summary>
    /// Initializes a new instance of <see cref="TenantHierarchyService"/>.
    /// </summary>
    public TenantHierarchyService(
        ITenantRepository tenantRepository,
        IMemoryCache cache,
        IStaticNavigationCatalogInvalidator? catalogInvalidator = null,
        ICacheService? distributedCache = null,
        ILogger<TenantHierarchyService>? logger = null
    )
    {
        _tenantRepository = tenantRepository;
        _cache = cache;
        _catalogInvalidator = catalogInvalidator;
        _distributedCache = distributedCache;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<bool> IsDescendantOrSameAsync(
        Guid parentTenantId,
        Guid targetTenantId,
        CancellationToken ct = default
    )
    {
        if (!await IsActiveTenantCachedAsync(targetTenantId, ct))
            return false;

        // Same active tenant is accessible
        if (parentTenantId == targetTenantId)
            return true;

        // Get target tenant's hierarchy path
        var targetPath = await GetHierarchyPathAsync(targetTenantId, ct);
        if (string.IsNullOrEmpty(targetPath))
            return false;

        // Check if parent tenant ID appears in target's hierarchy path
        // HierarchyPath format: "/grandparent-id/parent-id/self-id/"
        return targetPath.Contains($"/{parentTenantId}/");
    }

    private async Task<bool> IsActiveTenantCachedAsync(Guid tenantId, CancellationToken ct)
    {
        var activityStamp = _catalogInvalidator?.TenantActivityStamp ?? "0";
        var distKey = $"Tenant:hierarchy:active:{activityStamp}:{tenantId:N}";
        var (distHit, distCached) = await TryGetDistributedAsync<CachedBoolEntry>(distKey, ct);
        if (distHit && distCached is not null)
            return distCached.Value;

        if (_distributedCache is not null)
        {
            var active = await _tenantRepository.IsActiveTenantAsync(tenantId, ct);
            await TrySetDistributedAsync(
                distKey,
                new CachedBoolEntry(active),
                ActiveCheckCacheDuration,
                ct
            );
            return active;
        }

        var activeCacheKey = $"tenant_active_{tenantId:N}";
        if (_cache.TryGetValue(activeCacheKey, out bool cachedActive))
            return cachedActive;

        var isActive = await _tenantRepository.IsActiveTenantAsync(tenantId, ct);
        _cache.Set(activeCacheKey, isActive, CreateCacheOptions(ActiveCheckCacheDuration));
        return isActive;
    }

    /// <inheritdoc />
    public async Task<string?> GetHierarchyPathAsync(Guid tenantId, CancellationToken ct = default)
    {
        var activityStamp = _catalogInvalidator?.TenantActivityStamp ?? "0";
        var distKey = $"Tenant:hierarchy:path:{activityStamp}:{tenantId:N}";
        var (distHit, distCached) = await TryGetDistributedAsync<CachedStringEntry>(distKey, ct);
        if (distHit && distCached is not null)
            return distCached.Value;

        if (_distributedCache is not null)
        {
            var distTenant = await _tenantRepository.GetByIdAsync(tenantId, ct);
            if (
                distTenant == null
                || distTenant.IsDeleted
                || !distTenant.IsActive
                || distTenant.IsSuspended
            )
                return null;

            await TrySetDistributedAsync(
                distKey,
                new CachedStringEntry(distTenant.HierarchyPath),
                CacheDuration,
                ct
            );
            return distTenant.HierarchyPath;
        }

        var cacheKey = $"tenant_hierarchy_{tenantId}";

        if (_cache.TryGetValue(cacheKey, out string? cachedPath))
            return cachedPath;

        var tenant = await _tenantRepository.GetByIdAsync(tenantId, ct);
        if (tenant == null || tenant.IsDeleted || !tenant.IsActive || tenant.IsSuspended)
            return null;

        _cache.Set(cacheKey, tenant.HierarchyPath, CreateCacheOptions(CacheDuration));
        return tenant.HierarchyPath;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> GetDescendantIdsAsync(
        Guid parentTenantId,
        CancellationToken ct = default
    )
    {
        var activityStamp = _catalogInvalidator?.TenantActivityStamp ?? "0";
        var distKey = $"Tenant:hierarchy:descendants:{activityStamp}:{parentTenantId:N}";
        var (distHit, distCached) = await TryGetDistributedAsync<CachedGuidListEntry>(distKey, ct);
        if (distHit && distCached is not null)
            return distCached.Values;

        if (_distributedCache is not null)
        {
            var distDescendantIds = await LoadActiveParentDescendantIdsAsync(parentTenantId, ct);
            if (distDescendantIds is null)
                return Array.Empty<Guid>();

            await TrySetDistributedAsync(
                distKey,
                new CachedGuidListEntry(distDescendantIds),
                CacheDuration,
                ct
            );
            return distDescendantIds;
        }

        var cacheKey = $"tenant_descendants_{parentTenantId}";

        if (_cache.TryGetValue(cacheKey, out IReadOnlyList<Guid>? cachedIds) && cachedIds != null)
            return cachedIds;

        var descendantIds = await LoadActiveParentDescendantIdsAsync(parentTenantId, ct);
        if (descendantIds is null)
            return Array.Empty<Guid>();

        _cache.Set(cacheKey, descendantIds, CreateCacheOptions(CacheDuration));
        return descendantIds;
    }

    private async Task<IReadOnlyList<Guid>?> LoadActiveParentDescendantIdsAsync(
        Guid parentTenantId,
        CancellationToken ct
    )
    {
        var parentPath = await GetHierarchyPathAsync(parentTenantId, ct);
        if (string.IsNullOrEmpty(parentPath))
            return null;

        // Use ID-rooted lookup rather than prefix matching on parentPath because root tenants
        // created via API carry HierarchyPath="/", which would otherwise match children of all roots.
        var ids = await _tenantRepository.GetDescendantIdsAsync(parentTenantId, ct);
        return ids.Count == 0 ? Array.Empty<Guid>() : ids.ToList();
    }

    /// <inheritdoc />
    public async Task<Guid?> GetParentTenantIdAsync(Guid tenantId, CancellationToken ct = default)
    {
        var activityStamp = _catalogInvalidator?.TenantActivityStamp ?? "0";
        var distKey = $"Tenant:hierarchy:parent:{activityStamp}:{tenantId:N}";
        var (distHit, distCached) = await TryGetDistributedAsync<CachedNullableGuidEntry>(
            distKey,
            ct
        );
        if (distHit && distCached is not null)
            return distCached.Value;

        if (_distributedCache is not null)
        {
            var distTenant = await _tenantRepository.GetByIdAsync(tenantId, ct);
            if (distTenant == null)
                return null;

            await TrySetDistributedAsync(
                distKey,
                new CachedNullableGuidEntry(distTenant.ParentTenantId),
                CacheDuration,
                ct
            );
            return distTenant.ParentTenantId;
        }

        var cacheKey = $"tenant_parent_{tenantId}";

        if (_cache.TryGetValue(cacheKey, out Guid? cachedParentId))
            return cachedParentId;

        var tenant = await _tenantRepository.GetByIdAsync(tenantId, ct);
        if (tenant == null)
            return null;

        _cache.Set(cacheKey, tenant.ParentTenantId, CreateCacheOptions(CacheDuration));
        return tenant.ParentTenantId;
    }

    private async Task<(bool Hit, T? Value)> TryGetDistributedAsync<T>(
        string key,
        CancellationToken ct
    )
        where T : class
    {
        if (_distributedCache is null)
            return (false, null);

        try
        {
            var cached = await _distributedCache.GetAsync<T>(key, ct);
            return (cached is not null, cached);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Fall through to authoritative repository queries when Redis is unavailable.
            _logger?.LogWarning(
                ex,
                "Tenant hierarchy distributed cache read failed for key {CacheKey}; falling back to repository.",
                key
            );
            return (false, null);
        }
    }

    private async Task TrySetDistributedAsync<T>(
        string key,
        T value,
        TimeSpan duration,
        CancellationToken ct
    )
        where T : class
    {
        if (_distributedCache is null)
            return;

        try
        {
            await _distributedCache.SetAsync(key, value, duration, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger?.LogWarning(
                ex,
                "Tenant hierarchy distributed cache write failed for key {CacheKey}; continuing with authoritative repository result.",
                key
            );
        }
    }

    private MemoryCacheEntryOptions CreateCacheOptions(TimeSpan duration)
    {
        var options = new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = duration };
        if (_catalogInvalidator is not null)
            options.AddExpirationToken(_catalogInvalidator.GetTenantActivityChangeToken());
        return options;
    }
}
