using Identity.Domain.Entities;
using Identity.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Single-query active role summary projection for <see cref="AdminRepository"/>.
/// </summary>
public partial class UserRepository
{
    /// <summary>
    /// Loads only the active, non-deleted role summaries (direct + group-inherited) and must-change-password flag
    /// for an administrator in a single non-split SQL query for navigation and landing evaluation.
    /// </summary>
    public async Task<AdminActiveRoleSummariesLookup> GetActiveRoleSummariesAsync(
        Guid id,
        CancellationToken ct = default
    )
    {
        var now = DateTime.UtcNow;

        var projection = await DbSet
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AsSingleQuery()
            .Where(a => a.Id == id && !a.IsDeleted)
            .Select(a => new
            {
                a.Id,
                a.TenantId,
                a.MustChangePassword,
                DirectRoles = a
                    .UserRoles.Where(ar =>
                        ar.IsActive
                        && !ar.IsDeleted
                        && (!ar.ExpiresAt.HasValue || ar.ExpiresAt > now)
                        && ar.Role != null
                        && ar.Role.IsActive
                        && !ar.Role.IsDeleted
                    )
                    .Select(ar => new
                    {
                        ar.Id,
                        ar.RoleId,
                        ar.TenantId,
                        ar.InheritToChildren,
                        ar.ExpiresAt,
                        RoleCode = ar.Role.Code,
                        RoleNameEn = ar.Role.NameEn,
                        RoleNameAr = ar.Role.NameAr,
                        RolePriority = ar.Role.Priority,
                        RoleTenantId = ar.Role.TenantId,
                        ar.Role.IsTenantSuperAdmin,
                        ar.Role.IsSystem,
                        ar.Role.DefaultLandingTarget,
                        ar.Role.IsLandingEnforced,
                    })
                    .ToList(),
                GroupRoles = a
                    .UserGroupMemberships.Where(aug =>
                        !aug.IsDeleted && aug.UserGroup.IsActive && !aug.UserGroup.IsDeleted
                    )
                    .SelectMany(aug => aug.UserGroup.UserGroupRoles.Where(ugr => !ugr.IsDeleted))
                    .Where(ugr => ugr.Role != null && ugr.Role.IsActive && !ugr.Role.IsDeleted)
                    .Select(ugr => new
                    {
                        ugr.RoleId,
                        RoleCode = ugr.Role.Code,
                        RoleNameEn = ugr.Role.NameEn,
                        RoleNameAr = ugr.Role.NameAr,
                        RolePriority = ugr.Role.Priority,
                        RoleTenantId = ugr.Role.TenantId,
                        ugr.Role.IsTenantSuperAdmin,
                        ugr.Role.IsSystem,
                        ugr.Role.DefaultLandingTarget,
                        ugr.Role.IsLandingEnforced,
                    })
                    .ToList(),
            })
            .FirstOrDefaultAsync(ct);

        if (projection is null)
            return new AdminActiveRoleSummariesLookup(Handled: true, Admin: null);

        var admin = new global::Identity.Domain.Entities.User
        {
            Id = projection.Id,
            TenantId = projection.TenantId,
            MustChangePassword = projection.MustChangePassword,
        };

        var adminRoles = new List<UserRole>(
            projection.DirectRoles.Count + projection.GroupRoles.Count
        );
        var directRoleIds = new HashSet<Guid>();

        foreach (var d in projection.DirectRoles)
        {
            directRoleIds.Add(d.RoleId);
            adminRoles.Add(
                new UserRole
                {
                    Id = d.Id,
                    UserId = projection.Id,
                    RoleId = d.RoleId,
                    TenantId = d.TenantId,
                    InheritToChildren = d.InheritToChildren,
                    ExpiresAt = d.ExpiresAt,
                    IsActive = true,
                    IsDeleted = false,
                    Role = new Role
                    {
                        Id = d.RoleId,
                        Code = d.RoleCode,
                        NameEn = d.RoleNameEn,
                        NameAr = d.RoleNameAr,
                        Priority = d.RolePriority,
                        TenantId = d.RoleTenantId,
                        IsTenantSuperAdmin = d.IsTenantSuperAdmin,
                        IsSystem = d.IsSystem,
                        DefaultLandingTarget = d.DefaultLandingTarget,
                        IsLandingEnforced = d.IsLandingEnforced,
                        IsActive = true,
                        IsDeleted = false,
                    },
                }
            );
        }

        foreach (var g in projection.GroupRoles)
        {
            if (!directRoleIds.Add(g.RoleId))
                continue;

            adminRoles.Add(
                new UserRole
                {
                    Id = Guid.Empty,
                    UserId = projection.Id,
                    RoleId = g.RoleId,
                    TenantId = projection.TenantId,
                    InheritToChildren = false,
                    IsActive = true,
                    IsDeleted = false,
                    Role = new Role
                    {
                        Id = g.RoleId,
                        Code = g.RoleCode,
                        NameEn = g.RoleNameEn,
                        NameAr = g.RoleNameAr,
                        Priority = g.RolePriority,
                        TenantId = g.RoleTenantId,
                        IsTenantSuperAdmin = g.IsTenantSuperAdmin,
                        IsSystem = g.IsSystem,
                        DefaultLandingTarget = g.DefaultLandingTarget,
                        IsLandingEnforced = g.IsLandingEnforced,
                        IsActive = true,
                        IsDeleted = false,
                    },
                }
            );
        }

        admin.UserRoles = adminRoles;
        return new AdminActiveRoleSummariesLookup(Handled: true, Admin: admin);
    }
}
