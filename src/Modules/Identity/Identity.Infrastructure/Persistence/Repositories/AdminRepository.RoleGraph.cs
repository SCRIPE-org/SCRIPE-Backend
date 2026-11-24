using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Single-query projected role, group, and restriction graph loading for <see cref="AdminRepository"/>.
/// </summary>
public partial class AdminRepository
{
    /// <summary>
    /// Loads an administrator with tenant entitlements, direct active roles, group-inherited roles, and field restrictions in a single projected query.
    /// </summary>
    public async Task<Admin?> GetWithRolesAsync(Guid id, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var context = (IdentityDbContext)Context;

        // Execute flat AsNoTracking queries sequentially rather than multiple nested collection
        // projections in one Select(...) so EF Core never emits SQL APPLY (unsupported on SQLite).
        var adminRow = await DbSet
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.Id == id && !a.IsDeleted)
            .Select(a => new { Admin = a, Tenant = a.Tenant })
            .FirstOrDefaultAsync(ct);

        if (adminRow == null)
            return null;

        var admin = adminRow.Admin;
        var homeTenantId = admin.TenantId;

        var tenantPermissions = homeTenantId.HasValue
            ? await context
                .TenantPermissions.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(tp => tp.TenantId == homeTenantId.Value && !tp.IsDeleted && tp.IsActive)
                .Select(tp => new
                {
                    tp.Id,
                    tp.TenantId,
                    tp.PermissionId,
                    tp.IsActive,
                    tp.IsDeleted,
                    Resource = tp.Permission.Resource,
                    Action = tp.Permission.Action,
                    PlatformOnly = tp.Permission.PlatformOnly,
                })
                .ToListAsync(ct)
            : null;

        var activeRoles = await context
            .AdminRoles.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(ar =>
                ar.AdminId == id
                && ar.IsActive
                && !ar.IsDeleted
                && (!ar.ExpiresAt.HasValue || ar.ExpiresAt > now)
                && ar.Role != null
                && !ar.Role.IsDeleted
                && ar.Role.IsActive
            )
            .Select(ar => new
            {
                AdminRole = ar,
                Role = ar.Role,
                Tenant = ar.Tenant,
            })
            .ToListAsync(ct);

        var groupRoles = await context
            .AdminUserGroups.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(aug =>
                aug.AdminId == id
                && !aug.IsDeleted
                && aug.UserGroup.IsActive
                && !aug.UserGroup.IsDeleted
                && (aug.UserGroup.TenantId == null || aug.UserGroup.TenantId == homeTenantId)
            )
            .SelectMany(aug =>
                aug.UserGroup.UserGroupRoles.Where(ugr =>
                    !ugr.IsDeleted
                    && ugr.Role != null
                    && !ugr.Role.IsDeleted
                    && ugr.Role.IsActive
                )
            )
            .Select(ugr => ugr.Role!)
            .ToListAsync(ct);

        var roleIds = activeRoles
            .Select(r => r.Role!.Id)
            .Concat(groupRoles.Select(r => r.Id))
            .Distinct()
            .ToList();

        var rolePermsByRoleId =
            roleIds.Count > 0
                ? (
                    await context
                        .RolePermissions.IgnoreQueryFilters()
                        .AsNoTracking()
                        .Where(rp =>
                            roleIds.Contains(rp.RoleId)
                            && !rp.IsDeleted
                            && rp.Permission != null
                            && !rp.Permission.IsDeleted
                            && rp.Permission.IsActive
                        )
                        .Select(rp => new
                        {
                            rp.RoleId,
                            RolePermission = rp,
                            Permission = rp.Permission!,
                        })
                        .ToListAsync(ct)
                ).ToLookup(x => x.RoleId, x => (x.RolePermission, x.Permission))
                : null;

        var groupRestrictions = await context
            .AdminUserGroups.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(aug =>
                aug.AdminId == id
                && !aug.IsDeleted
                && aug.UserGroup.IsActive
                && !aug.UserGroup.IsDeleted
                && (aug.UserGroup.TenantId == null || aug.UserGroup.TenantId == homeTenantId)
            )
            .SelectMany(aug => aug.UserGroup.UserGroupRestrictions.Where(r => !r.IsDeleted))
            .Select(r => new { r.PermissionCode, r.RestrictedFieldsJson })
            .ToListAsync(ct);

        var tenantsById = new Dictionary<Guid, Tenant>();
        var rolesById = new Dictionary<Guid, Role>();
        var permissionsById = new Dictionary<Guid, Permission>();

        admin.Tenant = adminRow.Tenant;
        if (admin.Tenant != null)
        {
            tenantsById[admin.Tenant.Id] = admin.Tenant;
        }

        var adminRoles = new List<AdminRole>();

        foreach (var roleData in activeRoles)
        {
            var ar = roleData.AdminRole;
            var rolePerms =
                rolePermsByRoleId?[roleData.Role!.Id]
                ?? Enumerable.Empty<(RolePermission, Permission)>();
            ar.Role = ResolveRole(rolesById, roleData.Role!, rolePerms, permissionsById);
            ar.Tenant = ResolveTenant(tenantsById, roleData.Tenant);
            adminRoles.Add(ar);
        }

        var directRoleIds = adminRoles.Select(ar => ar.RoleId).ToHashSet();
        foreach (var groupRole in groupRoles)
        {
            if (directRoleIds.Contains(groupRole.Id))
                continue;

            directRoleIds.Add(groupRole.Id);

            var rolePerms =
                rolePermsByRoleId?[groupRole.Id]
                ?? Enumerable.Empty<(RolePermission, Permission)>();
            var syntheticAr = new AdminRole
            {
                Id = Guid.Empty,
                AdminId = admin.Id,
                RoleId = groupRole.Id,
                TenantId = admin.TenantId,
                IsActive = true,
                InheritToChildren = false,
                Role = ResolveRole(rolesById, groupRole, rolePerms, permissionsById),
            };
            adminRoles.Add(syntheticAr);
        }

        if (admin.Tenant != null)
        {
            admin.Tenant.TenantPermissions =
                tenantPermissions != null
                    ? tenantPermissions
                        .Select(tp =>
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

                            return new TenantPermission
                            {
                                Id = tp.Id,
                                TenantId = tp.TenantId,
                                PermissionId = tp.PermissionId,
                                IsActive = tp.IsActive,
                                IsDeleted = tp.IsDeleted,
                                Permission = permission,
                            };
                        })
                        .ToList()
                    : new List<TenantPermission>();
        }

        admin.AdminRoles = adminRoles;
        admin.GroupRestrictions = groupRestrictions
            .Select(r => (r.PermissionCode, r.RestrictedFieldsJson))
            .ToList();

        await PopulateActiveDelegationsAsync(
            admin,
            id,
            now,
            tenantPermissions?.Select(tp => (tp.Resource, tp.Action, tp.PlatformOnly)),
            ct
        );

        return admin;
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
    )
    {
        return permissions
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
}
