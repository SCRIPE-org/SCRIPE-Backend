using Core.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Service to check tenant hierarchy relationships using HierarchyPath.
/// Uses distributed <see cref="ICacheService"/> when available (safe across horizontal instances)
/// with local <see cref="IMemoryCache"/> fallback.
/// </summary>
public class TenantHierarchyService : ITenantHierarchyService
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IMemoryCache _cache;
    private readonly IStaticNavigationCatalogInvalidator? _catalogInvalidator;
    private readonly ICacheService? _distributedCache;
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
        ICacheService? distributedCache = null
    )
    {
        _tenantRepository = tenantRepository;
        _cache = cache;
        _catalogInvalidator = catalogInvalidator;
        _distributedCache = distributedCache;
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
        if (_distributedCache is not null)
        {
            var distKey = $"Tenant:hierarchy:active:{tenantId:N}";
            var distCached = await _distributedCache.GetAsync<CachedBoolEntry>(distKey, ct);
            if (distCached is not null)
                return distCached.Value;

            var active = await _tenantRepository.IsActiveTenantAsync(tenantId, ct);
            await _distributedCache.SetAsync(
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
        if (_distributedCache is not null)
        {
            var distKey = $"Tenant:hierarchy:path:{tenantId:N}";
            var distCached = await _distributedCache.GetAsync<CachedStringEntry>(distKey, ct);
            if (distCached is not null)
                return distCached.Value;

            var distTenant = await _tenantRepository.GetByIdAsync(tenantId, ct);
            if (
                distTenant == null
                || distTenant.IsDeleted
                || !distTenant.IsActive
                || distTenant.IsSuspended
            )
                return null;

            await _distributedCache.SetAsync(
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
        if (_distributedCache is not null)
        {
            var distKey = $"Tenant:hierarchy:descendants:{parentTenantId:N}";
            var distCached = await _distributedCache.GetAsync<CachedGuidListEntry>(distKey, ct);
            if (distCached is not null)
                return distCached.Values;

            var distParentPath = await GetHierarchyPathAsync(parentTenantId, ct);
            if (string.IsNullOrEmpty(distParentPath))
                return Array.Empty<Guid>();

            var distDescendants = await _tenantRepository.GetDescendantsAsync(distParentPath, ct);
            var distDescendantIds = distDescendants.Select(t => t.Id).ToList();
            await _distributedCache.SetAsync(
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

        // Get parent's hierarchy path first
        var parentPath = await GetHierarchyPathAsync(parentTenantId, ct);
        if (string.IsNullOrEmpty(parentPath))
            return Array.Empty<Guid>();

        // Get all tenants whose HierarchyPath starts with parent's path
        var descendants = await _tenantRepository.GetDescendantsAsync(parentPath, ct);
        var descendantIds = descendants.Select(t => t.Id).ToList();

        _cache.Set(cacheKey, (IReadOnlyList<Guid>)descendantIds, CreateCacheOptions(CacheDuration));
        return descendantIds;
    }

    /// <inheritdoc />
    public async Task<Guid?> GetParentTenantIdAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (_distributedCache is not null)
        {
            var distKey = $"Tenant:hierarchy:parent:{tenantId:N}";
            var distCached = await _distributedCache.GetAsync<CachedNullableGuidEntry>(distKey, ct);
            if (distCached is not null)
                return distCached.Value;

            var distTenant = await _tenantRepository.GetByIdAsync(tenantId, ct);
            if (distTenant == null)
                return null;

            await _distributedCache.SetAsync(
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

    private MemoryCacheEntryOptions CreateCacheOptions(TimeSpan duration)
    {
        var options = new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = duration };
        if (_catalogInvalidator is not null)
            options.AddExpirationToken(_catalogInvalidator.GetTenantActivityChangeToken());
        return options;
    }
}
