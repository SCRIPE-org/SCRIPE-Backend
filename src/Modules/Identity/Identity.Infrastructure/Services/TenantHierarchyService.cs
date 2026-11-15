using Core.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Service to check tenant hierarchy relationships using HierarchyPath.
/// Implements caching for performance.
/// </summary>
public class TenantHierarchyService : ITenantHierarchyService
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IMemoryCache _cache;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Initializes a new instance of <see cref="TenantHierarchyService"/>.
    /// </summary>
    public TenantHierarchyService(ITenantRepository tenantRepository, IMemoryCache cache)
    {
        _tenantRepository = tenantRepository;
        _cache = cache;
    }

    /// <inheritdoc />
    public async Task<bool> IsDescendantOrSameAsync(
        Guid parentTenantId,
        Guid targetTenantId,
        CancellationToken ct = default
    )
    {
        if (!await _tenantRepository.IsActiveTenantAsync(targetTenantId, ct))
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

    /// <inheritdoc />
    public async Task<string?> GetHierarchyPathAsync(Guid tenantId, CancellationToken ct = default)
    {
        var cacheKey = $"tenant_hierarchy_{tenantId}";

        if (_cache.TryGetValue(cacheKey, out string? cachedPath))
            return cachedPath;

        var tenant = await _tenantRepository.GetByIdAsync(tenantId, ct);
        if (tenant == null || tenant.IsDeleted || !tenant.IsActive || tenant.IsSuspended)
            return null;

        _cache.Set(cacheKey, tenant.HierarchyPath, CacheDuration);
        return tenant.HierarchyPath;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> GetDescendantIdsAsync(
        Guid parentTenantId,
        CancellationToken ct = default
    )
    {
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

        _cache.Set(cacheKey, (IReadOnlyList<Guid>)descendantIds, CacheDuration);
        return descendantIds;
    }

    /// <inheritdoc />
    public async Task<Guid?> GetParentTenantIdAsync(Guid tenantId, CancellationToken ct = default)
    {
        var cacheKey = $"tenant_parent_{tenantId}";

        if (_cache.TryGetValue(cacheKey, out Guid? cachedParentId))
            return cachedParentId;

        var tenant = await _tenantRepository.GetByIdAsync(tenantId, ct);
        if (tenant == null)
            return null;

        _cache.Set(cacheKey, tenant.ParentTenantId, CacheDuration);
        return tenant.ParentTenantId;
    }
}
