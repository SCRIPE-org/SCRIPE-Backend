using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Tenant Permission Repository component within the identity, billing, or system layers.
/// </summary>
public class TenantPermissionRepository : ITenantPermissionRepository
{
    private readonly IdentityDbContext _context;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantPermissionRepository"/>.
    /// </summary>
    public TenantPermissionRepository(IdentityDbContext context)
    {
        _context = context;
    }

    /// <inheritdoc />
    public async Task<List<TenantPermission>> GetByTenantIdAsync(
        Guid tenantId,
        CancellationToken ct
    )
    {
        // Must bypass tenant isolation filter — called from TenantPermissionManager
        // during system-level operations (e.g. admin creating a new tenant where
        // CurrentTenantId is null but we need to query the new tenant's permissions).
        return await _context
            .TenantPermissions.IgnoreQueryFilters()
            .AsNoTracking()
            .Include(tp => tp.Permission)
            .Where(tp => !tp.IsDeleted)
            .Where(new TenantPermissionByTenantSpec(tenantId))
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<List<Guid>> GetPermissionIdsForTenantAsync(
        Guid tenantId,
        CancellationToken ct
    )
    {
        // Must bypass tenant isolation filter — called from TenantPermissionManager
        // during system-level subscription sync operations.
        return await _context
            .TenantPermissions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(tp => !tp.IsDeleted)
            .Where(new TenantPermissionByTenantSpec(tenantId))
            .Select(tp => tp.PermissionId)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Get ALL tenant permissions INCLUDING soft-deleted ones.
    /// Required for resurrection logic to avoid unique constraint violations.
    /// </summary>
    public async Task<List<TenantPermission>> GetAllIncludingDeletedAsync(
        Guid tenantId,
        CancellationToken ct
    )
    {
        return await _context
            .TenantPermissions.IgnoreQueryFilters()
            .Where(new TenantPermissionByTenantSpec(tenantId))
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task AddRangeAsync(
        IEnumerable<TenantPermission> tenantPermissions,
        CancellationToken ct
    )
    {
        await _context.TenantPermissions.AddRangeAsync(tenantPermissions, ct);
    }

    /// <inheritdoc />
    public async Task AddAsync(TenantPermission tenantPermission, CancellationToken ct)
    {
        await _context.TenantPermissions.AddAsync(tenantPermission, ct);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid tenantId, Guid permissionId, CancellationToken ct)
    {
        var entity = await _context.TenantPermissions.FirstOrDefaultAsync(
            tp => tp.TenantId == tenantId && tp.PermissionId == permissionId,
            ct
        );
        if (entity != null)
        {
            _context.TenantPermissions.Remove(entity);
        }
    }

    /// <inheritdoc />
    public async Task<bool> TenantHasPermissionAsync(
        Guid tenantId,
        Guid permissionId,
        CancellationToken ct
    )
    {
        // Must bypass tenant isolation filter — may be called from system-level operations.
        return await _context
            .TenantPermissions.IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(
                tp => tp.TenantId == tenantId && tp.PermissionId == permissionId && !tp.IsDeleted,
                ct
            );
    }

    /// <summary>
    /// Hard delete ALL permissions for a tenant (ignoring soft-delete filters).
    /// Uses ExecuteDeleteAsync to bypass the AuditableEntityInterceptor
    /// which would otherwise convert this to a soft-delete.
    /// </summary>
    public async Task<int> RemoveAllDirectAsync(Guid tenantId, CancellationToken ct)
    {
        return await _context
            .TenantPermissions.IgnoreQueryFilters()
            .Where(new TenantPermissionByTenantSpec(tenantId))
            .ExecuteDeleteAsync(ct);
    }

    /// <inheritdoc />
    public async Task<int> HardDeletePermissionsFromTenantsAsync(
        IEnumerable<Guid> tenantIds,
        IEnumerable<Guid> permissionIds,
        CancellationToken ct
    )
    {
        var tenantIdList = tenantIds.ToList();
        var permIdList = permissionIds.ToList();
        if (tenantIdList.Count == 0 || permIdList.Count == 0)
            return 0;

        return await _context
            .TenantPermissions.IgnoreQueryFilters()
            .Where(tp => tenantIdList.Contains(tp.TenantId) && permIdList.Contains(tp.PermissionId))
            .ExecuteDeleteAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> FilterTenantIdsHavingAnyPermissionsAsync(
        IEnumerable<Guid> tenantIds,
        IEnumerable<Guid> permissionIds,
        CancellationToken ct
    )
    {
        var tenantIdList = tenantIds.ToList();
        var permIdList = permissionIds.ToList();
        if (tenantIdList.Count == 0 || permIdList.Count == 0)
            return [];

        return await _context
            .TenantPermissions.IgnoreQueryFilters()
            .Where(tp =>
                !tp.IsDeleted
                && tenantIdList.Contains(tp.TenantId)
                && permIdList.Contains(tp.PermissionId)
            )
            .Select(tp => tp.TenantId)
            .Distinct()
            .ToListAsync(ct);
    }
}
