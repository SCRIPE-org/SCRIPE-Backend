using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Single-query projected role, group, and restriction graph loading for <see cref="AdminRepository"/>.
/// </summary>
public partial class UserRepository
{
    /// <summary>
    /// Loads an administrator with tenant entitlements, direct active roles, group-inherited roles, and field restrictions in a single projected query.
    /// </summary>
    public async Task<global::Identity.Domain.Entities.User?> GetWithRolesAsync(Guid id, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var context = (IdentityDbContext)Context;

        // Execute flat AsNoTracking queries sequentially rather than multiple nested collection
        // projections in one Select(...) so EF Core never emits SQL APPLY (unsupported on SQLite).
        // Scalar EXISTS checks collapse unused group/grant/delegation lookups to zero extra queries.
        var adminRow = await DbSet
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.Id == id && !a.IsDeleted)
            .Select(a => new
            {
                Admin = a,
                Tenant = a.Tenant,
                HasActiveUserGroups = context.UserGroupMemberships.Any(aug =>
                    aug.UserId == id
                    && !aug.IsDeleted
                    && aug.UserGroup.IsActive
                    && !aug.UserGroup.IsDeleted
                    && (aug.UserGroup.TenantId == null || aug.UserGroup.TenantId == a.TenantId)
                ),
                HasActiveScopeGrants = context.ScopeGrants.Any(sg =>
                    sg.UserId == id
                    && !sg.IsDeleted
                    && !sg.IsRevoked
                    && (!sg.ExpiresAt.HasValue || sg.ExpiresAt > now)
                    && sg.Permission != null
                    && !sg.Permission.IsDeleted
                    && sg.Permission.IsActive
                ),
                HasActiveOperationalScopeGrants = context.OperationalScopeGrants.Any(og =>
                    og.UserId == id
                    && !og.IsDeleted
                    && !og.IsRevoked
                    && (!og.ExpiresAt.HasValue || og.ExpiresAt > now)
                ),
                HasActiveDelegations = context
                    .Set<UserDelegation>()
                    .Any(d =>
                        d.DelegateUserId == id
                        && d.TenantId == a.TenantId
                        && !d.IsDeleted
                        && d.RevokedAtUtc == null
                        && d.ExpiresAtUtc > now
                        && (
                            d.DelegationType == "VacationActingAs"
                            || d.DelegationType == "BreakGlass"
                            || d.DelegationType == "Delegation"
                        )
                    ),
            })
            .FirstOrDefaultAsync(ct);

        if (adminRow == null)
            return null;

        var admin = adminRow.Admin;
        var homeTenantId = admin.TenantId;

        var tenantPermissions = homeTenantId.HasValue
            ? await LoadTenantPermissionsAsync(context, homeTenantId.Value, ct)
            : null;

        var activeRoles = await context
            .UserRoles.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(ar =>
                ar.UserId == id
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

        var groupRoles = adminRow.HasActiveUserGroups
            ? await context
                .UserGroupMemberships.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(aug =>
                    aug.UserId == id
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
                .ToListAsync(ct)
            : [];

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

        var groupRestrictions = adminRow.HasActiveUserGroups
            ? (
                await context
                    .UserGroupMemberships.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(aug =>
                        aug.UserId == id
                        && !aug.IsDeleted
                        && aug.UserGroup.IsActive
                        && !aug.UserGroup.IsDeleted
                        && (
                            aug.UserGroup.TenantId == null || aug.UserGroup.TenantId == homeTenantId
                        )
                    )
                    .SelectMany(aug => aug.UserGroup.UserGroupRestrictions.Where(r => !r.IsDeleted))
                    .Select(r => new { r.PermissionCode, r.RestrictedFieldsJson })
                    .ToListAsync(ct)
            )
                .Select(r => (r.PermissionCode, r.RestrictedFieldsJson))
                .ToList()
            : [];

        var tenantsById = new Dictionary<Guid, Tenant>();
        var rolesById = new Dictionary<Guid, Role>();
        var permissionsById = new Dictionary<Guid, Permission>();

        admin.Tenant = adminRow.Tenant;
        if (admin.Tenant != null)
        {
            tenantsById[admin.Tenant.Id] = admin.Tenant;
        }

        var adminRoles = new List<UserRole>();

        foreach (var roleData in activeRoles)
        {
            var ar = roleData.AdminRole;
            var rolePerms = rolePermsByRoleId?[roleData.Role!.Id]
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

            var rolePerms = rolePermsByRoleId?[groupRole.Id]
                ?? Enumerable.Empty<(RolePermission, Permission)>();
            var syntheticAr = new UserRole
            {
                Id = Guid.Empty,
                UserId = admin.Id,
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
            admin.Tenant.TenantPermissions = HydrateTenantPermissions(
                tenantPermissions,
                permissionsById
            );
        }

        admin.UserRoles = adminRoles;
        admin.GroupRestrictions = groupRestrictions;

        if (adminRow.HasActiveScopeGrants || adminRow.HasActiveOperationalScopeGrants)
        {
            await PopulateActiveScopeGrantsAsync(
                admin,
                id,
                now,
                adminRow.HasActiveScopeGrants,
                adminRow.HasActiveOperationalScopeGrants,
                ct
            );
        }

        if (adminRow.HasActiveDelegations)
        {
            await PopulateActiveDelegationsAsync(
                admin,
                id,
                now,
                tenantPermissions?.Select(tp => (tp.Resource, tp.Action, tp.PlatformOnly)),
                ct
            );
        }

        return admin;
    }
}
