using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Role Permission Repository component within the identity, billing, or system layers.
/// </summary>
public class RolePermissionRepository : IRolePermissionRepository
{
    private readonly IdentityDbContext _context;

    /// <summary>
    /// Initializes a new instance of <see cref="RolePermissionRepository"/>.
    /// </summary>
    public RolePermissionRepository(IdentityDbContext context)
    {
        _context = context;
    }

    /// <inheritdoc />
    public async Task<List<RolePermission>> GetByRoleIdAsync(
        Guid roleId,
        CancellationToken ct = default
    )
    {
        return await _context
            .RolePermissions.AsNoTracking()
            .IgnoreQueryFilters() // Get ALL (Active + Deleted) to manage state correctly
            .Where(new RolePermissionByRoleSpec(roleId))
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<RolePermission?> GetAsync(
        Guid roleId,
        Guid permissionId,
        CancellationToken ct = default
    )
    {
        return await _context
            .RolePermissions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(rp => rp.RoleId == roleId && rp.PermissionId == permissionId, ct);
    }

    /// <inheritdoc />
    public async Task AddAsync(RolePermission rolePermission, CancellationToken ct = default)
    {
        await _context.RolePermissions.AddAsync(rolePermission, ct);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(RolePermission rolePermission, CancellationToken ct = default)
    {
        // Entity<T> handles Soft Delete automatically when State = Deleted
        _context.RolePermissions.Remove(rolePermission);
        await Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task<int> RemovePermissionsFromTenantRolesAsync(
        Guid tenantId,
        IEnumerable<Guid> permissionIds,
        CancellationToken ct = default
    )
    {
        var permIdSet = permissionIds.ToList();
        if (permIdSet.Count == 0)
            return 0;

        // Get all role IDs belonging to this tenant
        var tenantRoleIds = await _context
            .Set<Role>()
            .Where(new RoleByTenantSpec(tenantId))
            .Select(r => r.Id)
            .ToListAsync(ct);

        if (tenantRoleIds.Count == 0)
            return 0;

        // Find all role-permission records to remove
        var toRemove = await _context
            .RolePermissions.Where(rp =>
                tenantRoleIds.Contains(rp.RoleId) && permIdSet.Contains(rp.PermissionId)
            )
            .ToListAsync(ct);

        if (toRemove.Count == 0)
            return 0;

        _context.RolePermissions.RemoveRange(toRemove);
        return toRemove.Count;
    }

    /// <inheritdoc />
    public async Task<int> HardDeletePermissionsFromTenantRolesAsync(
        IEnumerable<Guid> tenantIds,
        IEnumerable<Guid> permissionIds,
        CancellationToken ct = default
    )
    {
        var tenantIdList = tenantIds.ToList();
        var permIdList = permissionIds.ToList();
        if (tenantIdList.Count == 0 || permIdList.Count == 0)
            return 0;

        // Get all role IDs belonging to these tenants (including soft-deleted roles)
        var roleIds = await _context
            .Set<Role>()
            .IgnoreQueryFilters()
            .Where(r => r.TenantId != null && tenantIdList.Contains(r.TenantId.Value))
            .Select(r => r.Id)
            .ToListAsync(ct);

        if (roleIds.Count == 0)
            return 0;

        // Find locked roles among them (DB trigger blocks delete on locked roles)
        var lockedRoleIds = await _context
            .Set<Role>()
            .IgnoreQueryFilters()
            .Where(r => roleIds.Contains(r.Id) && r.IsPermissionLocked)
            .Select(r => r.Id)
            .ToListAsync(ct);

        // Temporarily unlock locked roles
        if (lockedRoleIds.Count > 0)
        {
            await _context
                .Set<Role>()
                .IgnoreQueryFilters()
                .Where(r => lockedRoleIds.Contains(r.Id))
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.IsPermissionLocked, false), ct);
        }

        // Hard-delete role permissions via ExecuteDeleteAsync
        var deleted = await _context
            .RolePermissions.IgnoreQueryFilters()
            .Where(rp => roleIds.Contains(rp.RoleId) && permIdList.Contains(rp.PermissionId))
            .ExecuteDeleteAsync(ct);

        // Re-lock the roles that were locked before
        if (lockedRoleIds.Count > 0)
        {
            await _context
                .Set<Role>()
                .IgnoreQueryFilters()
                .Where(r => lockedRoleIds.Contains(r.Id))
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.IsPermissionLocked, true), ct);
        }

        return deleted;
    }

    /// <inheritdoc />
    public async Task<List<RolePermission>> GetActiveWithRestrictedFieldsByResourceAsync(
        string permissionResource,
        CancellationToken ct = default
    )
    {
        // No global IsDeleted query filter exists in this codebase (Oracle boolean-filter
        // limitation -- see BaseDbContext's own note), so both the row and its role are
        // filtered explicitly, same discipline every other method in this class already
        // follows. RolePermission has no TenantId of its own, so there is no ambient
        // tenant filter to worry about here -- this genuinely reads across every tenant,
        // which is the point (see IFieldRestrictionQuery's own doc comment for why).
        var resourceLower = permissionResource.ToLower();
        return await _context
            .RolePermissions.Where(rp =>
                !rp.IsDeleted
                && !rp.Role.IsDeleted
                && rp.RestrictedFieldsJson != null
                && rp.Permission.Resource.ToLower() == resourceLower
            )
            .ToListAsync(ct);
    }
}
