using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Tenant-scoped bulk update and soft-deletion routines for <see cref="UserGroupRepository"/>.
/// </summary>
public partial class UserGroupRepository
{
    /// <summary>
    /// Soft-deletes all active user groups belonging to the specified tenant identifiers.
    /// </summary>
    public async Task<int> BulkSoftDeleteByTenantIdsAsync(
        IEnumerable<Guid> tenantIds,
        Guid? deletedBy = null,
        CancellationToken ct = default
    )
    {
        var tenantIdList = tenantIds.ToList();
        if (tenantIdList.Count == 0)
            return 0;

        return await AsQueryable()
            .Where(g =>
                !g.IsDeleted && g.TenantId.HasValue && tenantIdList.Contains(g.TenantId.Value)
            )
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(g => g.IsDeleted, true)
                        .SetProperty(g => g.DeletedAt, DateTime.UtcNow)
                        .SetProperty(g => g.DeletedBy, deletedBy),
                ct
            );
    }

    /// <summary>
    /// Soft-deletes accessible user groups and either cascades deletion to members or detaches memberships.
    /// </summary>
    public async Task<int> BulkDeleteAsync(
        IEnumerable<Guid> groupIds,
        bool cascadeAdmins = false,
        CancellationToken ct = default
    )
    {
        var requestedIds = groupIds.ToList();
        if (requestedIds.Count == 0)
            return 0;

        // Tenant fence: AdminUserGroups has no TenantId column, so all downstream writes key off fenced group IDs.
        var groupIdList = await NarrowToAccessibleAsync(requestedIds, ct);
        if (groupIdList.Count == 0)
            return 0;

        var context = (IdentityDbContext)Context;
        var count = await AsQueryable()
            .Where(g => !g.IsDeleted && groupIdList.Contains(g.Id))
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(g => g.IsDeleted, true)
                        .SetProperty(g => g.DeletedAt, DateTime.UtcNow),
                ct
            );

        if (count == 0)
            return 0;

        if (cascadeAdmins)
        {
            var adminIdsToCascade = await GetCascadeAdminIdsAsync(context, groupIdList, ct);
            if (adminIdsToCascade.Count > 0)
            {
                await context
                    .Users.Where(a =>
                        !a.IsDeleted && adminIdsToCascade.Contains(a.Id) && !a.IsProtected
                    )
                    .ExecuteUpdateAsync(
                        setters =>
                            setters
                                .SetProperty(a => a.IsDeleted, true)
                                .SetProperty(a => a.DeletedAt, DateTime.UtcNow),
                        ct
                    );
            }

            return count;
        }

        await DetachMembershipsWithFallbackRoleAsync(context, groupIdList, ct);
        return count;
    }

    /// <summary>
    /// Updates the active status of accessible user groups and optionally cascades to non-protected members.
    /// </summary>
    public async Task<int> BulkUpdateStatusAsync(
        IEnumerable<Guid> groupIds,
        bool isActive,
        bool cascadeAdmins = false,
        CancellationToken ct = default
    )
    {
        var requestedIds = groupIds.ToList();
        if (requestedIds.Count == 0)
            return 0;

        // Tenant fence: cascade reads AdminUserGroups which carries no TenantId filter.
        var groupIdList = await NarrowToAccessibleAsync(requestedIds, ct);
        if (groupIdList.Count == 0)
            return 0;

        var context = (IdentityDbContext)Context;
        var count = await AsQueryable()
            .Where(g => !g.IsDeleted && groupIdList.Contains(g.Id))
            .ExecuteUpdateAsync(setters => setters.SetProperty(g => g.IsActive, isActive), ct);

        if (count > 0 && cascadeAdmins)
        {
            var adminIdsToCascade = await GetCascadeAdminIdsAsync(context, groupIdList, ct);
            if (adminIdsToCascade.Count > 0)
            {
                await context
                    .Users.Where(a =>
                        !a.IsDeleted && adminIdsToCascade.Contains(a.Id) && !a.IsProtected
                    )
                    .ExecuteUpdateAsync(
                        setters => setters.SetProperty(a => a.IsActive, isActive),
                        ct
                    );
            }
        }

        return count;
    }

    private async Task<List<Guid>> NarrowToAccessibleAsync(
        IReadOnlyCollection<Guid> requestedIds,
        CancellationToken ct
    )
    {
        return await AsQueryable()
            .Where(g => requestedIds.Contains(g.Id))
            .Select(g => g.Id)
            .ToListAsync(ct);
    }

    private static async Task<List<Guid>> GetCascadeAdminIdsAsync(
        IdentityDbContext context,
        List<Guid> groupIdList,
        CancellationToken ct
    )
    {
        return await context
            .UserGroupMemberships.Where(aug => groupIdList.Contains(aug.UserGroupId))
            .Select(aug => aug.UserId)
            .Distinct()
            .ToListAsync(ct);
    }

    private static async Task DetachMembershipsWithFallbackRoleAsync(
        IdentityDbContext context,
        List<Guid> groupIdList,
        CancellationToken ct
    )
    {
        var adminUserGroupsToDelete = await context
            .UserGroupMemberships.Where(aug => groupIdList.Contains(aug.UserGroupId))
            .ToListAsync(ct);

        if (adminUserGroupsToDelete.Count == 0)
            return;

        var affectedAdminIds = adminUserGroupsToDelete.Select(a => a.UserId).Distinct().ToList();
        context.UserGroupMemberships.RemoveRange(adminUserGroupsToDelete);
        await context.SaveChangesAsync(ct);

        var adminsNeedingFallback = await context
            .Users.Where(a => affectedAdminIds.Contains(a.Id) && !a.IsDeleted)
            .Where(a => !context.UserRoles.Any(ar => ar.UserId == a.Id && !ar.IsDeleted))
            .Where(a => !context.UserGroupMemberships.Any(aug => aug.UserId == a.Id && !aug.IsDeleted))
            .Select(a => a.Id)
            .ToListAsync(ct);

        if (adminsNeedingFallback.Count == 0)
            return;

        var defaultRole = await context
            .Roles.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Code == "SYSTEM_DEFAULT", ct);

        if (defaultRole == null)
            return;

        var newFallbackRoles = adminsNeedingFallback.Select(adminId => new UserRole
        {
            Id = Guid.NewGuid(),
            UserId = adminId,
            RoleId = defaultRole.Id,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        });
        await context.UserRoles.AddRangeAsync(newFallbackRoles, ct);
        await context.SaveChangesAsync(ct);
    }
}
