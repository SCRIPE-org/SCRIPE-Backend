using Core.Domain.Specifications;
using Identity.Domain.Entities;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Paginated role queries, direct permission mutations, and bulk deletion for <see cref="RoleRepository"/>.
/// </summary>
public partial class RoleRepository
{
    /// <summary>
    /// Retrieves a paginated list of roles filtered by tenant scope and search text.
    /// </summary>
    public async Task<(IReadOnlyList<Role> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? tenantId = null,
        string? search = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        bool strictTenantFilter = false,
        CancellationToken ct = default
    )
    {
        var query = AsNoTrackingIgnoreFilters()
            .Where(r => !r.IsDeleted)
            .AsSplitQuery() // Prevent Cartesian explosion with multiple collection includes
            .Include(r => r.RolePermissions)
                .ThenInclude(rp => rp.Permission)
            .Include(r => r.UserGroupRoles)
                .ThenInclude(ugr => ugr.UserGroup)
            .AsQueryable();

        if (strictTenantFilter)
        {
            query = query.Where(r => r.TenantId == tenantId);
        }
        else
        {
            if (accessibleTenantIds != null)
            {
                query = query.Where(r =>
                    r.TenantId.HasValue && accessibleTenantIds.Contains(r.TenantId.Value)
                );
            }
            else if (!tenantId.HasValue)
            {
                query = query.Where(r => r.TenantId == null);
            }

            if (tenantId.HasValue)
            {
                query = query.Where(r => r.TenantId == tenantId);
            }
        }

        if (!string.IsNullOrEmpty(search))
            query = query.Where(new RoleSearchSpec(search));

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderBy(r => r.Priority)
            .ThenBy(r => r.NameEn)
            .ThenBy(r => r.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    /// <summary>
    /// Counts how many administrator assignments reference the specified role.
    /// </summary>
    public async Task<int> CountAdminsWithRoleAsync(Guid roleId, CancellationToken ct = default)
    {
        var context = (IdentityDbContext)Context;
        return await context.AdminRoles.Where(new AdminRoleByRoleSpec(roleId)).CountAsync(ct);
    }

    /// <summary>
    /// Soft-deletes all active roles belonging to the specified tenant identifiers.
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

        // Preserve guardian protection flags for potential un-deletion; permanent cleanup clears them.
        return await AsQueryable()
            .Where(r =>
                !r.IsDeleted && r.TenantId.HasValue && tenantIdList.Contains(r.TenantId.Value)
            )
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(r => r.IsDeleted, true)
                        .SetProperty(r => r.DeletedAt, DateTime.UtcNow)
                        .SetProperty(r => r.DeletedBy, deletedBy),
                ct
            );
    }

    /// <summary>
    /// Retrieves the distinct administrator IDs assigned to the specified role.
    /// </summary>
    public async Task<IReadOnlyList<Guid>> GetAdminIdsByRoleIdAsync(
        Guid roleId,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;
        return await context
            .AdminRoles.Where(new AdminRoleByRoleSpec(roleId))
            .Select(ar => ar.AdminId)
            .Distinct()
            .ToListAsync(ct);
    }

    /// <summary>
    /// Counts active roles owned by a tenant bypassing ambient query filters.
    /// </summary>
    public async Task<int> CountByTenantIdAsync(Guid tenantId, CancellationToken ct = default)
    {
        return await DbSet
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r => r.TenantId == tenantId && !r.IsDeleted)
            .CountAsync(ct);
    }

    /// <summary>
    /// Retrieves all role-permission mappings for a role including soft-deleted entries for audit tracking.
    /// </summary>
    public async Task<List<RolePermission>> GetRolePermissionsIncludingDeletedAsync(
        Guid roleId,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;
        return await context
            .RolePermissions.AsNoTracking()
            .IgnoreQueryFilters()
            .Where(new RolePermissionByRoleSpec(roleId))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Hard-deletes all role-permission mappings for a role bypassing soft-delete filters.
    /// </summary>
    public async Task<int> RemoveAllPermissionsDirectAsync(
        Guid roleId,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;
        return await context
            .RolePermissions.IgnoreQueryFilters()
            .Where(new RolePermissionByRoleSpec(roleId))
            .ExecuteDeleteAsync(ct);
    }

    /// <summary>
    /// Inserts a batch of role-permission mappings directly and persists changes immediately.
    /// </summary>
    public async Task AddPermissionsDirectAsync(
        IEnumerable<RolePermission> permissions,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;
        await context.RolePermissions.AddRangeAsync(permissions, ct);
        await context.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Soft-deletes multiple non-system, deletable roles by identifier.
    /// </summary>
    public async Task<int> BulkDeleteAsync(
        IEnumerable<Guid> roleIds,
        CancellationToken ct = default
    )
    {
        var roleIdList = roleIds.ToList();
        if (roleIdList.Count == 0)
            return 0;

        var context = (IdentityDbContext)Context;
        return await AsQueryable()
            .Where(r =>
                !r.IsDeleted
                && roleIdList.Contains(r.Id)
                && !r.IsSystem
                && r.IsDeletable
                && !r.IsTenantSuperAdmin
                && !r.IsDefaultRole
                && !context.AdminRoles.Any(ar => ar.RoleId == r.Id && ar.IsActive && !ar.IsDeleted)
            )
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(r => r.IsDeleted, true)
                        .SetProperty(r => r.DeletedAt, DateTime.UtcNow),
                ct
            );
    }

    /// <summary>
    /// Rewrites <see cref="Role.DefaultLandingTarget"/> and advances concurrency tokens for all non-deleted roles
    /// matching <paramref name="oldMenuTarget"/> in the active unit-of-work transaction.
    /// </summary>
    public async Task<int> UpdateLandingTargetByMenuSlugAsync(
        string oldMenuTarget,
        string newMenuTarget,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(oldMenuTarget))
            return 0;

        var normalizedOld = oldMenuTarget.Trim().ToLowerInvariant();
        var normalizedNew = string.IsNullOrWhiteSpace(newMenuTarget)
            ? null
            : newMenuTarget.Trim().ToLowerInvariant();

        var roles = await DbSet
            .IgnoreQueryFilters()
            .Where(r =>
                !r.IsDeleted
                && r.DefaultLandingTarget != null
                && r.DefaultLandingTarget.ToLower() == normalizedOld
            )
            .ToListAsync(ct);

        if (roles.Count == 0)
            return 0;

        var now = DateTime.UtcNow;
        foreach (var role in roles)
        {
            role.DefaultLandingTarget = normalizedNew;
            role.ModifiedAt = now;
            role.AdvanceRowVersion();
        }

        return roles.Count;
    }

    /// <inheritdoc />
    public async Task<Role?> GetByCodeForTenantOrSystemAsync(
        string code,
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(code))
            return null;

        var trimmed = code.Trim();
        return await DbSet
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r =>
                !r.IsDeleted
                && r.IsActive
                && r.Code == trimmed
                && (r.TenantId == tenantId || (r.TenantId == null && r.IsSystem))
            )
            .OrderBy(r => r.TenantId == tenantId ? 0 : 1)
            .FirstOrDefaultAsync(ct);
    }
}
