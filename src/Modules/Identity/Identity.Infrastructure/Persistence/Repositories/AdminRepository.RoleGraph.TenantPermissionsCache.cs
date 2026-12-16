using Core.Application.Abstractions;
using Core.Application.Caching;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Tenant-scoped caching and graph materialization helpers for
/// <see cref="AdminRepository.GetWithRolesAsync"/>.
/// </summary>
public partial class AdminRepository
{
    private static readonly TimeSpan TenantEntitlementsCacheTtl = TimeSpan.FromMinutes(5);

    internal sealed record CachedTenantPermissionItem(
        Guid Id,
        Guid TenantId,
        Guid PermissionId,
        bool IsActive,
        bool IsDeleted,
        string Resource,
        string Action,
        bool PlatformOnly
    );

    internal sealed record CachedTenantPermissionList(List<CachedTenantPermissionItem> Items);

    /// <summary>
    /// Builds the tenant-scoped <see cref="ICacheService"/> key storing active entitlements for
    /// <paramref name="tenantId"/> under the <c>Permissions:</c> invalidation prefix.
    /// </summary>
    public static string BuildTenantEntitlementsCacheKey(Guid tenantId) =>
        TenantCacheScope.BuildScopedPrefix(
            tenantId,
            $"Permissions:TenantEntitlements:{tenantId:N}"
        );

    /// <summary>
    /// Evicts cached role-graph tenant permission entitlements for <paramref name="tenantId"/>.
    /// </summary>
    public static Task EvictTenantEntitlementsAsync(
        ICacheService? cacheService,
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        if (cacheService is null || tenantId == Guid.Empty)
        {
            return Task.CompletedTask;
        }

        return cacheService.RemoveAsync(BuildTenantEntitlementsCacheKey(tenantId), ct);
    }

    private async Task<List<CachedTenantPermissionItem>> LoadTenantPermissionsAsync(
        IdentityDbContext context,
        Guid tenantId,
        CancellationToken ct
    )
    {
        if (_cacheService is not null)
        {
            var cacheKey = BuildTenantEntitlementsCacheKey(tenantId);
            var cached = await _cacheService.GetAsync<CachedTenantPermissionList>(cacheKey, ct);
            if (cached?.Items is not null)
            {
                return cached.Items;
            }

            var loaded = await QueryTenantPermissionsAsync(context, tenantId, ct);
            await _cacheService.SetAsync(
                cacheKey,
                new CachedTenantPermissionList(loaded),
                TenantEntitlementsCacheTtl,
                ct
            );
            return loaded;
        }

        return await QueryTenantPermissionsAsync(context, tenantId, ct);
    }

    private static Task<List<CachedTenantPermissionItem>> QueryTenantPermissionsAsync(
        IdentityDbContext context,
        Guid tenantId,
        CancellationToken ct
    ) =>
        context
            .TenantPermissions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(tp => tp.TenantId == tenantId && !tp.IsDeleted && tp.IsActive)
            .Select(tp => new CachedTenantPermissionItem(
                tp.Id,
                tp.TenantId,
                tp.PermissionId,
                tp.IsActive,
                tp.IsDeleted,
                tp.Permission.Resource,
                tp.Permission.Action,
                tp.Permission.PlatformOnly
            ))
            .ToListAsync(ct);

    private static List<TenantPermission> HydrateTenantPermissions(
        IReadOnlyList<CachedTenantPermissionItem>? tenantPermissions,
        Dictionary<Guid, Permission> permissionsById
    )
    {
        if (tenantPermissions is null || tenantPermissions.Count == 0)
        {
            return new List<TenantPermission>();
        }

        var result = new List<TenantPermission>(tenantPermissions.Count);
        foreach (var tp in tenantPermissions)
        {
            if (!permissionsById.TryGetValue(tp.PermissionId, out var permission))
            {
                permission = new Permission
                {
                    Id = tp.PermissionId,
                    Resource = tp.Resource,
                    Action = tp.Action,
                    PlatformOnly = tp.PlatformOnly,
                };
                permissionsById[tp.PermissionId] = permission;
            }

            result.Add(
                new TenantPermission
                {
                    Id = tp.Id,
                    TenantId = tp.TenantId,
                    PermissionId = tp.PermissionId,
                    IsActive = tp.IsActive,
                    IsDeleted = tp.IsDeleted,
                    Permission = permission,
                }
            );
        }

        return result;
    }

    private static Tenant? ResolveTenant(Dictionary<Guid, Tenant> tenantsById, Tenant? tenant)
    {
        if (tenant == null)
            return null;

        if (!tenantsById.TryGetValue(tenant.Id, out var canonical))
        {
            canonical = tenant;
            tenantsById[tenant.Id] = canonical;
        }

        return canonical;
    }

    private static Role ResolveRole(
        Dictionary<Guid, Role> rolesById,
        Role role,
        IEnumerable<(RolePermission RolePermission, Permission Permission)> permissions,
        Dictionary<Guid, Permission> permissionsById
    )
    {
        if (!rolesById.TryGetValue(role.Id, out var canonical))
        {
            canonical = role;
            canonical.RolePermissions = MaterializeRolePermissions(permissions, permissionsById);
            rolesById[role.Id] = canonical;
        }

        return canonical;
    }

    private static List<RolePermission> MaterializeRolePermissions(
        IEnumerable<(RolePermission RolePermission, Permission Permission)> permissions,
        Dictionary<Guid, Permission> permissionsById
    ) =>
        permissions
            .Select(p =>
            {
                if (!permissionsById.TryGetValue(p.Permission.Id, out var canonicalPermission))
                {
                    canonicalPermission = p.Permission;
                    permissionsById[canonicalPermission.Id] = canonicalPermission;
                }

                p.RolePermission.Permission = canonicalPermission;
                return p.RolePermission;
            })
            .ToList();
}
