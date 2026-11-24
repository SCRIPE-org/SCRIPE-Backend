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

        var projection = await DbSet
            .IgnoreQueryFilters()
            .Where(a => a.Id == id && !a.IsDeleted)
            .Select(a => new
            {
                Admin = a,
                Tenant = a.Tenant,
                TenantPermissions = a.Tenant != null
                    ? a
                        .Tenant.TenantPermissions.Where(tp => !tp.IsDeleted && tp.IsActive)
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
                        .ToList()
                    : null,
                ActiveRoles = a
                    .AdminRoles.Where(ar =>
                        ar.IsActive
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
                        Permissions = ar
                            .Role.RolePermissions.Where(rp =>
                                !rp.IsDeleted
                                && rp.Permission != null
                                && !rp.Permission.IsDeleted
                                && rp.Permission.IsActive
                            )
                            .Select(rp => new { RolePermission = rp, Permission = rp.Permission })
                            .ToList(),
                    })
                    .ToList(),
                GroupRoles = a
                    .AdminUserGroups.Where(aug =>
                        !aug.IsDeleted
                        && aug.UserGroup.IsActive
                        && !aug.UserGroup.IsDeleted
                        && (aug.UserGroup.TenantId == null || aug.UserGroup.TenantId == a.TenantId)
                    )
                    .SelectMany(aug =>
                        aug.UserGroup.UserGroupRoles.Where(ugr =>
                            !ugr.IsDeleted
                            && ugr.Role != null
                            && !ugr.Role.IsDeleted
                            && ugr.Role.IsActive
                        )
                    )
                    .Select(ugr => new
                    {
                        Role = ugr.Role,
                        Permissions = ugr
                            .Role.RolePermissions.Where(rp =>
                                !rp.IsDeleted
                                && rp.Permission != null
                                && !rp.Permission.IsDeleted
                                && rp.Permission.IsActive
                            )
                            .Select(rp => new { RolePermission = rp, Permission = rp.Permission })
                            .ToList(),
                    })
                    .ToList(),
                GroupRestrictions = a
                    .AdminUserGroups.Where(aug =>
                        !aug.IsDeleted
                        && aug.UserGroup.IsActive
                        && !aug.UserGroup.IsDeleted
                        && (aug.UserGroup.TenantId == null || aug.UserGroup.TenantId == a.TenantId)
                    )
                    .SelectMany(aug => aug.UserGroup.UserGroupRestrictions.Where(r => !r.IsDeleted))
                    .Select(r => new { r.PermissionCode, r.RestrictedFieldsJson })
                    .ToList(),
            })
            .AsNoTracking()
            .FirstOrDefaultAsync(ct);

        if (projection == null)
            return null;

        var admin = projection.Admin;
        var tenantsById = new Dictionary<Guid, Tenant>();
        var rolesById = new Dictionary<Guid, Role>();
        var permissionsById = new Dictionary<Guid, Permission>();

        admin.Tenant = projection.Tenant;
        if (admin.Tenant != null)
        {
            tenantsById[admin.Tenant.Id] = admin.Tenant;
        }

        var adminRoles = new List<AdminRole>();

        foreach (var roleData in projection.ActiveRoles)
        {
            var ar = roleData.AdminRole;
            ar.Role = ResolveRole(
                rolesById,
                roleData.Role,
                roleData.Permissions.Select(p => (p.RolePermission, p.Permission)),
                permissionsById
            );
            ar.Tenant = ResolveTenant(tenantsById, roleData.Tenant);
            adminRoles.Add(ar);
        }

        var directRoleIds = adminRoles.Select(ar => ar.RoleId).ToHashSet();
        foreach (var groupRole in projection.GroupRoles)
        {
            if (directRoleIds.Contains(groupRole.Role.Id))
                continue;

            directRoleIds.Add(groupRole.Role.Id);

            var syntheticAr = new AdminRole
            {
                Id = Guid.Empty,
                AdminId = admin.Id,
                RoleId = groupRole.Role.Id,
                TenantId = admin.TenantId,
                IsActive = true,
                InheritToChildren = false,
                Role = ResolveRole(
                    rolesById,
                    groupRole.Role,
                    groupRole.Permissions.Select(p => (p.RolePermission, p.Permission)),
                    permissionsById
                ),
            };
            adminRoles.Add(syntheticAr);
        }

        if (admin.Tenant != null)
        {
            admin.Tenant.TenantPermissions =
                projection.TenantPermissions != null
                    ? projection
                        .TenantPermissions.Select(tp =>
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
        admin.GroupRestrictions = projection
            .GroupRestrictions.Select(r => (r.PermissionCode, r.RestrictedFieldsJson))
            .ToList();

        await PopulateActiveDelegationsAsync(
            admin,
            id,
            now,
            projection.TenantPermissions?.Select(tp => (tp.Resource, tp.Action, tp.PlatformOnly)),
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
