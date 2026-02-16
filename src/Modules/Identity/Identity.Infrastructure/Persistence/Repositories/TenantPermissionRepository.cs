using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

public class TenantPermissionRepository : ITenantPermissionRepository
{
    private readonly IdentityDbContext _context;

    public TenantPermissionRepository(IdentityDbContext context)
    {
        _context = context;
    }

    public async Task<List<TenantPermission>> GetByTenantIdAsync(
        Guid tenantId,
        CancellationToken ct
    )
    {
        return await _context
            .TenantPermissions.AsNoTracking()
            .Include(tp => tp.Permission)
            .Where(new TenantPermissionByTenantSpec(tenantId))
            .ToListAsync(ct);
    }

    public async Task<List<Guid>> GetPermissionIdsForTenantAsync(
        Guid tenantId,
        CancellationToken ct
    )
    {
        return await _context
            .TenantPermissions.AsNoTracking()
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

    public async Task AddRangeAsync(
        IEnumerable<TenantPermission> tenantPermissions,
        CancellationToken ct
    )
    {
        await _context.TenantPermissions.AddRangeAsync(tenantPermissions, ct);
    }

    public async Task AddAsync(TenantPermission tenantPermission, CancellationToken ct)
    {
        await _context.TenantPermissions.AddAsync(tenantPermission, ct);
    }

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

    public async Task<bool> TenantHasPermissionAsync(
        Guid tenantId,
        Guid permissionId,
        CancellationToken ct
    )
    {
        return await _context
            .TenantPermissions.AsNoTracking()
            .AnyAsync(tp => tp.TenantId == tenantId && tp.PermissionId == permissionId, ct);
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
            .TenantPermissions.Where(tp =>
                tenantIdList.Contains(tp.TenantId) && permIdList.Contains(tp.PermissionId)
            )
            .Select(tp => tp.TenantId)
            .Distinct()
            .ToListAsync(ct);
    }
}
