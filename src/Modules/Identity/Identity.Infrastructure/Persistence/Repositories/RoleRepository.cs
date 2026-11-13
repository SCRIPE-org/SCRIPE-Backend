// FILE-EXCEPTION: file length
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Role Repository component within the identity, billing, or system layers.
/// </summary>
public class RoleRepository : Repository<Role, Guid>, IRoleRepository
{
    public RoleRepository(IdentityDbContext context)
        : base(context) { }

    public async Task<Role?> GetByCodeAsync(string code, CancellationToken ct = default)
    {
        return await AsNoTracking().FirstOrDefaultAsync(r => r.Code == code, ct);
    }

    public async Task<Role?> GetWithPermissionsAsync(Guid id, CancellationToken ct = default)
    {
        return await DbSet
            .IgnoreQueryFilters()
            .AsSplitQuery() // Prevent Cartesian explosion with multiple collection includes
            .Include(r => r.RolePermissions.Where(rp => !rp.IsDeleted))
                .ThenInclude(rp => rp.Permission)
            .Include(r => r.UserGroupRoles.Where(ugr => !ugr.IsDeleted))
                .ThenInclude(ugr => ugr.UserGroup)
            .FirstOrDefaultAsync(r => r.Id == id && !r.IsDeleted, ct);
    }

    public async Task<IReadOnlyList<Role>> GetByTenantAsync(
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking().Where(r => r.TenantId == tenantId).ToListAsync(ct);
    }

    public async Task<Role?> GetTenantSuperAdminRoleAsync(
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        // Must bypass tenant isolation filter — this is called from
        // SubscriptionChangedEventHandler where the acting admin may be
        // a system admin (CurrentTenantId = null) creating a NEW tenant.
        // Without IgnoreQueryFilters, the EF filter blocks access to the
        // new tenant's roles because TenantId != CurrentTenantId(null).
        return await DbSet
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                r => r.TenantId == tenantId && r.IsTenantSuperAdmin && !r.IsDeleted,
                ct
            );
    }

    public async Task<Role?> GetByIdIgnoringFiltersAsync(Guid id, CancellationToken ct = default)
    {
        // Bypasses tenant isolation filter for system-level event handlers
        // that operate on tenant data from a system admin context.
        return await DbSet
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.Id == id && !r.IsDeleted, ct);
    }

    public async Task<bool> CodeExistsAsync(
        string code,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .AnyAsync(r => r.Code == code && (!excludeId.HasValue || r.Id != excludeId.Value), ct);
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
            .Where(r => distinctIds.Contains(r.Id))
            .Select(r => r.Id)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Role>> GetByIdsAsync(
        IEnumerable<Guid> ids,
        CancellationToken ct = default
    )
    {
        var distinctIds = ids.Distinct().ToArray();
        if (distinctIds.Length == 0)
            return Array.Empty<Role>();

        return await AsNoTracking().Where(r => distinctIds.Contains(r.Id)).ToListAsync(ct);
    }

    public async Task<(IReadOnlyList<Role> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? tenantId = null,
        string? search = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        bool strictTenantFilter = false, // When true, strictly matches tenantId (including null)
        CancellationToken ct = default
    )
    {
        var query = AsNoTrackingIgnoreFilters()
            .AsSplitQuery() // Prevent Cartesian explosion with multiple collection includes
            .Include(r => r.RolePermissions)
                .ThenInclude(rp => rp.Permission)
            .Include(r => r.UserGroupRoles)
                .ThenInclude(ugr => ugr.UserGroup) // Needed for GroupNames in RoleListItemResponse
            .AsQueryable();

        // Strict tenant filtering: exact match (used by current-tenant roles endpoint)
        if (strictTenantFilter)
        {
            // Strictly filter by tenantId (including null for system roles)
            query = query.Where(r => r.TenantId == tenantId);
        }
        else
        {
            // Standard filtering with accessible tenants
            if (accessibleTenantIds != null)
            {
                query = query.Where(r =>
                    r.TenantId.HasValue && accessibleTenantIds.Contains(r.TenantId.Value)
                );
            }
            else if (!tenantId.HasValue)
            {
                // System/Platform scope with no drill-down -> ONLY system roles (TenantId == null)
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

    public async Task<int> CountAdminsWithRoleAsync(Guid roleId, CancellationToken ct = default)
    {
        var context = (IdentityDbContext)Context;
        return await context.AdminRoles.Where(new AdminRoleByRoleSpec(roleId)).CountAsync(ct);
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

        // Only set soft-delete flags. Guardian protection flags are preserved
        // so they can be restored if the tenant is un-deleted.
        // The IdentitySoftDeleteCleanupJob.PreCleanupAsync() clears them
        // right before permanent deletion.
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

    public async Task<int> CountByTenantIdAsync(Guid tenantId, CancellationToken ct = default)
    {
        return await DbSet
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r => r.TenantId == tenantId && !r.IsDeleted)
            .CountAsync(ct);
    }

    public async Task<List<RolePermission>> GetRolePermissionsIncludingDeletedAsync(
        Guid roleId,
        CancellationToken ct = default
    )
    {
        // Access RolePermissions set directly to ignore soft delete filters
        // Needed to resurrect soft-deleted permissions instead of inserting duplicates (which violates unique constraints)
        // USE AS NO TRACKING: We only use this for Audit logs. We don't want these entities in the ChangeTracker
        // because we are about to Nuke-and-Pave them.
        var context = (IdentityDbContext)Context;
        return await context
            .RolePermissions.AsNoTracking()
            .IgnoreQueryFilters()
            .Where(new RolePermissionByRoleSpec(roleId))
            .ToListAsync(ct);
    }

    public async Task<int> RemoveAllPermissionsDirectAsync(
        Guid roleId,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;
        // Hard Delete all permissions for this role (ignoring global query filters)
        return await context
            .RolePermissions.IgnoreQueryFilters()
            .Where(new RolePermissionByRoleSpec(roleId))
            .ExecuteDeleteAsync(ct);
    }

    public async Task AddPermissionsDirectAsync(
        IEnumerable<RolePermission> permissions,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;
        // Explicitly use the DbSet to add range
        await context.RolePermissions.AddRangeAsync(permissions, ct);
        // We must save changes here as AddRange doesn't execute immediately
        await context.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<Role>> SearchByNameAsync(
        string query,
        int maxResults = 10,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(new RoleSearchSpec(query))
            .OrderBy(r => r.NameEn)
            .Take(maxResults)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Lightweight count — NO Include(), NO entity loading, just SELECT COUNT(*).
    /// </summary>
    public async Task<int> CountAsync(
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTrackingIgnoreFilters(); // NO Include()!

        if (accessibleTenantIds != null)
        {
            if (accessibleTenantIds.Count == 0)
                return 0;
            query = query.Where(r =>
                r.TenantId.HasValue && accessibleTenantIds.Contains(r.TenantId.Value)
            );
        }
        else
        {
            // System/Platform scope with no drill-down -> ONLY system roles (TenantId == null)
            query = query.Where(r => r.TenantId == null);
        }

        return await query.CountAsync(ct);
    }

    public async Task<int> BulkDeleteAsync(
        IEnumerable<Guid> roleIds,
        CancellationToken ct = default
    )
    {
        var roleIdList = roleIds.ToList();
        if (roleIdList.Count == 0)
            return 0;

        // Delete roles that match the IDs, and are not system roles, and are deletable
        return await AsQueryable()
            .Where(r => !r.IsDeleted && roleIdList.Contains(r.Id) && !r.IsSystem && r.IsDeletable)
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(r => r.IsDeleted, true)
                        .SetProperty(r => r.DeletedAt, DateTime.UtcNow),
                ct
            );
    }
}
