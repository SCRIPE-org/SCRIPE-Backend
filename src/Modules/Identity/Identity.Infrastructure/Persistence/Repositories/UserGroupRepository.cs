// FILE-EXCEPTION: file length
using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the User Group Repository component within the identity, billing, or system layers.
/// </summary>
public class UserGroupRepository : Repository<UserGroup, Guid>, IUserGroupRepository
{
    public UserGroupRepository(IdentityDbContext context)
        : base(context) { }

    public async Task<(IReadOnlyList<UserGroup> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? tenantId = null,
        string? search = null,
        bool? isActive = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        bool strictTenantFilter = false,
        CancellationToken ct = default
    )
    {
        var query = AsNoTrackingIgnoreFilters()
            .Include(g => g.AdminUserGroups)
            .Include(g => g.UserGroupRoles)
            .AsQueryable();

        if (strictTenantFilter)
        {
            // Strict filtering: explicitly match tenantId, even if it is null (System groups)
            query = query.Where(g => g.TenantId == tenantId);
        }
        else if (tenantId.HasValue)
        {
            query = query.Where(g => g.TenantId == tenantId.Value);
        }
        else if (accessibleTenantIds != null)
        {
            // Restrict to accessible tenants
            var idList = accessibleTenantIds.ToList();
            query = query.Where(g => g.TenantId.HasValue && idList.Contains(g.TenantId.Value));
        }
        else
        {
            // System/Platform scope with no drill-down -> ONLY system user groups (TenantId == null)
            query = query.Where(g => g.TenantId == null);
        }

        if (isActive.HasValue)
            query = query.Where(g => g.IsActive == isActive.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.ToLowerInvariant();
            query = query.Where(g =>
                g.NameEn.ToLower().Contains(s)
                || g.NameAr.ToLower().Contains(s)
                || g.Code.ToLower().Contains(s)
            );
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderBy(g => g.NameEn)
            .ThenBy(g => g.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<UserGroup?> GetByIdWithDetailsAsync(Guid id, CancellationToken ct = default)
    {
        return await AsQueryable()
            .AsSplitQuery()
            .Include(g => g.Tenant)
            .Include(g => g.AdminUserGroups)
                .ThenInclude(aug => aug.Admin)
            .Include(g => g.UserGroupRoles)
                .ThenInclude(ugr => ugr.Role)
                    .ThenInclude(r => r.RolePermissions)
                        .ThenInclude(rp => rp.Permission)
            .Include(g => g.UserGroupRestrictions)
            .FirstOrDefaultAsync(g => g.Id == id, ct);
    }

    public async Task<IReadOnlyList<Guid>> GetExistingIdsAsync(
        IEnumerable<Guid> ids,
        CancellationToken ct = default
    )
    {
        var distinctIds = ids.Distinct().ToArray();
        if (distinctIds.Length == 0)
            return Array.Empty<Guid>();

        return await AsNoTracking()
            .Where(g => distinctIds.Contains(g.Id))
            .Select(g => g.Id)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<UserGroup>> GetByTenantIdAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTrackingIgnoreFilters()
            .Include(g => g.AdminUserGroups)
            .Include(g => g.UserGroupRoles)
            .Where(g => g.TenantId == tenantId)
            .OrderBy(g => g.NameEn)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<UserGroup>> GetGroupsForAdminAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(g => g.AdminUserGroups.Any(aug => aug.AdminId == adminId))
            .OrderBy(g => g.NameEn)
            .ToListAsync(ct);
    }

    public async Task<bool> CodeExistsInTenantAsync(
        string code,
        Guid? tenantId,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .AnyAsync(
                g =>
                    g.TenantId == tenantId
                    && g.Code == code
                    && (!excludeId.HasValue || g.Id != excludeId.Value),
                ct
            );
    }

    public async Task AddMembersAsync(
        Guid groupId,
        IEnumerable<Guid> adminIds,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;

        // Get existing memberships to skip duplicates (idempotent)
        var existingAdminIds = await context
            .AdminUserGroups.Where(aug => aug.UserGroupId == groupId)
            .Select(aug => aug.AdminId)
            .ToListAsync(ct);

        var newMembers = adminIds
            .Where(id => !existingAdminIds.Contains(id))
            .Select(adminId => new AdminUserGroup
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                UserGroupId = groupId,
            })
            .ToList();

        if (newMembers.Count > 0)
        {
            await context.AdminUserGroups.AddRangeAsync(newMembers, ct);
            await context.SaveChangesAsync(ct);
        }
    }

    public async Task<bool> RemoveMemberAsync(
        Guid groupId,
        Guid adminId,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;
        var membership = await context.AdminUserGroups.FirstOrDefaultAsync(
            aug => aug.UserGroupId == groupId && aug.AdminId == adminId,
            ct
        );

        if (membership == null)
            return false;

        context.AdminUserGroups.Remove(membership);
        await context.SaveChangesAsync(ct);
        return true;
    }

    public async Task SetRolesAsync(
        Guid groupId,
        IEnumerable<Guid> roleIds,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;
        var distinctRoleIds = roleIds.Distinct().ToList();

        // Get all existing roles including soft deleted
        var existing = await context
            .UserGroupRoles.IgnoreQueryFilters()
            .Where(ugr => ugr.UserGroupId == groupId)
            .ToListAsync(ct);

        var existingDict = existing.ToDictionary(e => e.RoleId);
        var newRoles = new List<UserGroupRole>();

        foreach (var roleId in distinctRoleIds)
        {
            if (existingDict.TryGetValue(roleId, out var existingRole))
            {
                // If it exists but was deleted, restore it
                if (existingRole.IsDeleted)
                {
                    existingRole.IsDeleted = false;
                    existingRole.DeletedAt = null;
                    existingRole.DeletedBy = null;
                    context.UserGroupRoles.Update(existingRole);
                }
            }
            else
            {
                // Truly new role
                newRoles.Add(
                    new UserGroupRole
                    {
                        Id = Guid.NewGuid(),
                        UserGroupId = groupId,
                        RoleId = roleId,
                    }
                );
            }
        }

        // Determine what to remove
        var toRemove = existing
            .Where(e => !distinctRoleIds.Contains(e.RoleId) && !e.IsDeleted)
            .ToList();

        if (toRemove.Any())
            context.UserGroupRoles.RemoveRange(toRemove);

        if (newRoles.Any())
            await context.UserGroupRoles.AddRangeAsync(newRoles, ct);

        await context.SaveChangesAsync(ct);
    }

    public async Task SetRestrictionsAsync(
        Guid groupId,
        IEnumerable<UserGroupRestriction> restrictions,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;

        var incomingRestrictions = restrictions
            .GroupBy(r => r.PermissionCode)
            .Select(g => g.First())
            .ToList();

        var existing = await context
            .UserGroupRestrictions.IgnoreQueryFilters()
            .Where(r => r.UserGroupId == groupId)
            .ToListAsync(ct);

        var existingDict = existing.ToDictionary(e => e.PermissionCode);
        var newRestrictions = new List<UserGroupRestriction>();

        foreach (var r in incomingRestrictions)
        {
            if (existingDict.TryGetValue(r.PermissionCode, out var existingRestriction))
            {
                // Update existing
                existingRestriction.RestrictedFieldsJson = r.RestrictedFieldsJson;
                if (existingRestriction.IsDeleted)
                {
                    existingRestriction.IsDeleted = false;
                    existingRestriction.DeletedAt = null;
                    existingRestriction.DeletedBy = null;
                }
                context.UserGroupRestrictions.Update(existingRestriction);
            }
            else
            {
                // Add new
                newRestrictions.Add(
                    new UserGroupRestriction
                    {
                        Id = Guid.NewGuid(),
                        UserGroupId = groupId,
                        PermissionCode = r.PermissionCode,
                        RestrictedFieldsJson = r.RestrictedFieldsJson,
                    }
                );
            }
        }

        var toRemove = existing
            .Where(e =>
                !incomingRestrictions.Any(ir => ir.PermissionCode == e.PermissionCode)
                && !e.IsDeleted
            )
            .ToList();

        if (toRemove.Any())
            context.UserGroupRestrictions.RemoveRange(toRemove);

        if (newRestrictions.Any())
            await context.UserGroupRestrictions.AddRangeAsync(newRestrictions, ct);

        await context.SaveChangesAsync(ct);
    }

    public async Task<int> CountByTenantIdAsync(Guid tenantId, CancellationToken ct = default)
    {
        return await AsNoTrackingIgnoreFilters().CountAsync(g => g.TenantId == tenantId, ct);
    }

    public async Task<IReadOnlyList<Guid>> GetMemberAdminIdsAsync(
        Guid groupId,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;
        return await context
            .AdminUserGroups.Where(aug => aug.UserGroupId == groupId)
            .Select(aug => aug.AdminId)
            .Distinct()
            .ToListAsync(ct);
    }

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
    /// Narrows a caller-supplied set of group ids to the ones this caller may actually act on.
    ///
    /// <para>
    /// WHY THIS EXISTS, and why it is a fence rather than a filter. Both bulk writes below cascade
    /// into <c>AdminUserGroups</c> — hard-deleting its rows on the non-cascade path, and reading it
    /// to pick admins to deactivate on the other. <c>AdminUserGroup</c> is a junction with **no
    /// <c>TenantId</c> column at all**, so <c>BaseDbContext.ApplyTenantFilters</c> attaches no query
    /// filter to it and none can be attached: that method only filters entities that have a
    /// <c>Guid</c>/<c>Guid?</c> <c>TenantId</c> property. The id list is therefore the only place a
    /// tenant boundary can be imposed on those writes.
    /// </para>
    ///
    /// <para>
    /// Before this existed, the two callers took their ids from two different unfenced sources: the
    /// filter-based bulk handlers read them through <c>GetPagedAsync</c>, which starts from
    /// <c>AsNoTrackingIgnoreFilters()</c> and, given no tenant argument, applied no tenant predicate
    /// at all; and the id-list handlers decrypted them straight from the request. Either way the
    /// group soft-delete itself was contained — it goes through <c>AsQueryable()</c>, which keeps
    /// the ambient filter — while the junction cleanup was not, so one request could strip every
    /// admin in every tenant out of every group they belonged to, by hard delete.
    /// </para>
    ///
    /// <para>
    /// <c>AsQueryable()</c> is <c>DbSet.Where(e =&gt; !e.IsDeleted)</c>, so this read carries the
    /// ambient tenant filter and the soft-delete predicate. Ids the caller cannot see are dropped
    /// silently rather than refused: the count these methods return is the number of rows actually
    /// written, so a partially-narrowed request reports honestly without disclosing that the missing
    /// ids exist.
    /// </para>
    ///
    /// <para>
    /// WHAT THIS DOES NOT FIX. The ambient filter is
    /// <c>TenantId == null || TenantId == CurrentTenantId</c>, so platform-owned groups remain
    /// visible — and therefore actionable — to every tenant. That is a product-wide property of the
    /// filter, tracked separately; narrowing it here for user groups alone would leave the same hole
    /// everywhere else while making this one class look like the rule.
    /// </para>
    /// </summary>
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

    public async Task<int> BulkDeleteAsync(
        IEnumerable<Guid> groupIds,
        bool cascadeAdmins = false,
        CancellationToken ct = default
    )
    {
        var requestedIds = groupIds.ToList();
        if (requestedIds.Count == 0)
            return 0;

        // THE TENANT FENCE. Every write below keys off this list, and two of them reach tables that
        // cannot be fenced any other way -- see NarrowToAccessibleAsync for why that is structural
        // rather than an oversight. Narrowing here, once, is what makes the rest of the method safe.
        var groupIdList = await NarrowToAccessibleAsync(requestedIds, ct);
        if (groupIdList.Count == 0)
            return 0;

        var context = (IdentityDbContext)Context;

        // 1. Soft delete the groups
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

        // 2. Cascade logic
        if (cascadeAdmins)
        {
            // Soft delete all admins in these groups
            var adminIdsToCascade = await context
                .AdminUserGroups.Where(aug => groupIdList.Contains(aug.UserGroupId))
                .Select(aug => aug.AdminId)
                .Distinct()
                .ToListAsync(ct);

            if (adminIdsToCascade.Count > 0)
            {
                await context
                    .Admins.Where(a =>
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
        }
        else
        {
            // Unassign admins from these groups (hard delete the junction)
            var adminUserGroupsToDelete = await context
                .AdminUserGroups.Where(aug => groupIdList.Contains(aug.UserGroupId))
                .ToListAsync(ct);

            if (adminUserGroupsToDelete.Count > 0)
            {
                var affectedAdminIds = adminUserGroupsToDelete
                    .Select(a => a.AdminId)
                    .Distinct()
                    .ToList();
                context.AdminUserGroups.RemoveRange(adminUserGroupsToDelete);
                await context.SaveChangesAsync(ct);

                // Find admins who now have ZERO roles and ZERO groups
                var adminsNeedingFallback = await context
                    .Admins.Where(a => affectedAdminIds.Contains(a.Id) && !a.IsDeleted)
                    .Where(a => !context.AdminRoles.Any(ar => ar.AdminId == a.Id))
                    .Where(a => !context.AdminUserGroups.Any(aug => aug.AdminId == a.Id))
                    .Select(a => a.Id)
                    .ToListAsync(ct);

                if (adminsNeedingFallback.Count > 0)
                {
                    // Find the System_default role
                    var defaultRole = await context
                        .Roles.AsNoTracking()
                        .FirstOrDefaultAsync(r => r.Code == "SYSTEM_DEFAULT", ct);

                    if (defaultRole != null)
                    {
                        var newFallbackRoles = adminsNeedingFallback.Select(adminId => new AdminRole
                        {
                            Id = Guid.NewGuid(),
                            AdminId = adminId,
                            RoleId = defaultRole.Id,
                            IsActive = true,
                            CreatedAt = DateTime.UtcNow,
                        });
                        await context.AdminRoles.AddRangeAsync(newFallbackRoles, ct);
                        await context.SaveChangesAsync(ct);
                    }
                }
            }
        }

        return count;
    }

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

        // Same fence as BulkDeleteAsync, for the same reason: the cascade below reads
        // AdminUserGroups, which carries no tenant filter and cannot carry one.
        var groupIdList = await NarrowToAccessibleAsync(requestedIds, ct);
        if (groupIdList.Count == 0)
            return 0;

        var context = (IdentityDbContext)Context;

        var count = await AsQueryable()
            .Where(g => !g.IsDeleted && groupIdList.Contains(g.Id))
            .ExecuteUpdateAsync(setters => setters.SetProperty(g => g.IsActive, isActive), ct);

        if (count > 0 && cascadeAdmins)
        {
            var adminIdsToCascade = await context
                .AdminUserGroups.Where(aug => groupIdList.Contains(aug.UserGroupId))
                .Select(aug => aug.AdminId)
                .Distinct()
                .ToListAsync(ct);

            if (adminIdsToCascade.Count > 0)
            {
                await context
                    .Admins.Where(a =>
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

    /// <inheritdoc />
    public async Task<List<UserGroupRestriction>> GetActiveRestrictionsByResourceAsync(
        string permissionResource,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;

        // PermissionCode may be stored bare ("employees") or dotted ("employees.view") --
        // both shapes exist in this table, so both are matched. No global IsDeleted filter
        // exists in this codebase (Oracle boolean-filter limitation), so the row and its
        // group are filtered explicitly, same as GetActiveWithRestrictedFieldsByResourceAsync's
        // role-side counterpart.
        var resourceLower = permissionResource.ToLower();
        var dottedPrefix = resourceLower + ".";
        return await context
            .UserGroupRestrictions.Where(r =>
                !r.IsDeleted
                && !r.UserGroup.IsDeleted
                && (
                    r.PermissionCode.ToLower() == resourceLower
                    || r.PermissionCode.ToLower().StartsWith(dottedPrefix)
                )
            )
            .ToListAsync(ct);
    }
}
