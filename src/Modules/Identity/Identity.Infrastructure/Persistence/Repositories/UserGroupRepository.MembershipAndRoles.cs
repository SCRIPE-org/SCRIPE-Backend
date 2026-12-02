using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Group membership, role synchronization, and field-restriction persistence for <see cref="UserGroupRepository"/>.
/// </summary>
public partial class UserGroupRepository
{
    /// <summary>
    /// Idempotently adds administrator memberships to the specified user group.
    /// </summary>
    public async Task AddMembersAsync(
        Guid groupId,
        IEnumerable<Guid> adminIds,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;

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

    /// <summary>
    /// Removes an administrator membership from a user group if present.
    /// </summary>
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

    /// <summary>
    /// Synchronizes role assignments for a user group, restoring soft-deleted entries where applicable.
    /// </summary>
    public async Task SetRolesAsync(
        Guid groupId,
        IEnumerable<Guid> roleIds,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;
        var distinctRoleIds = roleIds.Distinct().ToList();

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

        var toRemove = existing
            .Where(e => !distinctRoleIds.Contains(e.RoleId) && !e.IsDeleted)
            .ToList();

        if (toRemove.Any())
            context.UserGroupRoles.RemoveRange(toRemove);

        if (newRoles.Any())
            await context.UserGroupRoles.AddRangeAsync(newRoles, ct);

        await context.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Synchronizes field-level permission restrictions for a user group.
    /// </summary>
    public async Task SetRestrictionsAsync(
        Guid groupId,
        IEnumerable<UserGroupRestriction> restrictions,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;

        var incomingRestrictions = restrictions
            .GroupBy(r => r.PermissionCode, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();

        var existing = await context
            .UserGroupRestrictions.IgnoreQueryFilters()
            .Where(r => r.UserGroupId == groupId)
            .ToListAsync(ct);

        var existingDict = existing
            .GroupBy(e => e.PermissionCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var newRestrictions = new List<UserGroupRestriction>();

        foreach (var r in incomingRestrictions)
        {
            if (existingDict.TryGetValue(r.PermissionCode, out var existingRestriction))
            {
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
                !incomingRestrictions.Any(ir =>
                    string.Equals(
                        ir.PermissionCode,
                        e.PermissionCode,
                        StringComparison.OrdinalIgnoreCase
                    )
                ) && !e.IsDeleted
            )
            .ToList();

        if (toRemove.Any())
            context.UserGroupRestrictions.RemoveRange(toRemove);

        if (newRestrictions.Any())
            await context.UserGroupRestrictions.AddRangeAsync(newRestrictions, ct);

        await context.SaveChangesAsync(ct);
    }

    /// <inheritdoc />
    public async Task<List<UserGroupRestriction>> GetActiveRestrictionsByResourceAsync(
        string permissionResource,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;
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
