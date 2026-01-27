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

    public TenantHierarchyService(ITenantRepository tenantRepository, IMemoryCache cache)
    {
        _tenantRepository = tenantRepository;
        _cache = cache;
    }

    public async Task<bool> IsDescendantOrSameAsync(
        Guid parentTenantId,
        Guid targetTenantId,
        CancellationToken ct = default
    )
    {
        // Same tenant = always accessible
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

    public async Task<string?> GetHierarchyPathAsync(Guid tenantId, CancellationToken ct = default)
    {
        var cacheKey = $"tenant_hierarchy_{tenantId}";

        if (_cache.TryGetValue(cacheKey, out string? cachedPath))
            return cachedPath;

        var tenant = await _tenantRepository.GetByIdAsync(tenantId, ct);
        if (tenant == null)
            return null;

        _cache.Set(cacheKey, tenant.HierarchyPath, CacheDuration);
        return tenant.HierarchyPath;
    }
}
