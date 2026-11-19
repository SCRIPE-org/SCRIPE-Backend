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
                    )
                    .Select(ar => new
                    {
                        AdminRole = ar,
                        Role = ar.Role,
                        Tenant = ar.Tenant,
                        Permissions = ar
                            .Role.RolePermissions.Where(rp => !rp.IsDeleted)
                            .Select(rp => new { RolePermission = rp, Permission = rp.Permission })
                            .ToList(),
                    })
                    .ToList(),
                GroupRoles = a
                    .AdminUserGroups.Where(aug =>
                        !aug.IsDeleted && aug.UserGroup.IsActive && !aug.UserGroup.IsDeleted
                    )
                    .SelectMany(aug => aug.UserGroup.UserGroupRoles.Where(ugr => !ugr.IsDeleted))
                    .Select(ugr => new
                    {
                        Role = ugr.Role,
                        Permissions = ugr
                            .Role.RolePermissions.Where(rp => !rp.IsDeleted)
                            .Select(rp => new { RolePermission = rp, Permission = rp.Permission })
                            .ToList(),
                    })
                    .ToList(),
                GroupRestrictions = a
                    .AdminUserGroups.Where(aug =>
                        !aug.IsDeleted && aug.UserGroup.IsActive && !aug.UserGroup.IsDeleted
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
        admin.Tenant = projection.Tenant;
        if (admin.Tenant != null)
        {
            admin.Tenant.TenantPermissions =
                projection.TenantPermissions != null
                    ? projection
                        .TenantPermissions.Select(tp => new TenantPermission
                        {
                            Id = tp.Id,
                            TenantId = tp.TenantId,
                            PermissionId = tp.PermissionId,
                            IsActive = tp.IsActive,
                            IsDeleted = tp.IsDeleted,
                            Permission = new Permission
                            {
                                Id = tp.PermissionId,
                                Resource = tp.Resource,
                                Action = tp.Action,
                                PlatformOnly = tp.PlatformOnly,
                            },
                        })
                        .ToList()
                    : new List<TenantPermission>();
        }

        var adminRoles = new List<AdminRole>();

        foreach (var roleData in projection.ActiveRoles)
        {
            var ar = roleData.AdminRole;
            ar.Role = roleData.Role;
            ar.Tenant = roleData.Tenant;
            ar.Role.RolePermissions = MaterializeRolePermissions(
                roleData.Permissions.Select(p => (p.RolePermission, p.Permission))
            );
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
                Role = groupRole.Role,
            };
            syntheticAr.Role.RolePermissions = MaterializeRolePermissions(
                groupRole.Permissions.Select(p => (p.RolePermission, p.Permission))
            );
            adminRoles.Add(syntheticAr);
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

    private static List<RolePermission> MaterializeRolePermissions(
        IEnumerable<(RolePermission RolePermission, Permission Permission)> permissions
    )
    {
        return permissions
            .Select(p =>
            {
                p.RolePermission.Permission = p.Permission;
                return p.RolePermission;
            })
            .ToList();
    }
}
