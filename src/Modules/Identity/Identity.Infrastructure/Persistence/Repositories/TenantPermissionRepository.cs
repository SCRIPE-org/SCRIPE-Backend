using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

public class TenantPermissionRepository : ITenantPermissionRepository
{
    private readonly IdentityDbContext _context;

    public TenantPermissionRepository(IdentityDbContext context)
    {
        _context = context;
    }

    public async Task<List<TenantPermission>> GetByTenantIdAsync(Guid tenantId, CancellationToken ct)
    {
        return await _context.TenantPermissions
            .AsNoTracking()
            .Include(tp => tp.Permission)
            .Where(tp => tp.TenantId == tenantId)
            .ToListAsync(ct);
    }

    public async Task<List<Guid>> GetPermissionIdsForTenantAsync(Guid tenantId, CancellationToken ct)
    {
        return await _context.TenantPermissions
            .AsNoTracking()
            .Where(tp => tp.TenantId == tenantId)
            .Select(tp => tp.PermissionId)
            .ToListAsync(ct);
    }

    public async Task AddRangeAsync(IEnumerable<TenantPermission> tenantPermissions, CancellationToken ct)
    {
        await _context.TenantPermissions.AddRangeAsync(tenantPermissions, ct);
    }

    public async Task AddAsync(TenantPermission tenantPermission, CancellationToken ct)
    {
        await _context.TenantPermissions.AddAsync(tenantPermission, ct);
    }

    public async Task DeleteAsync(Guid tenantId, Guid permissionId, CancellationToken ct)
    {
        var entity = await _context.TenantPermissions
            .FirstOrDefaultAsync(tp => tp.TenantId == tenantId && tp.PermissionId == permissionId, ct);
        if (entity != null)
        {
            _context.TenantPermissions.Remove(entity);
        }
    }

    public async Task<bool> TenantHasPermissionAsync(Guid tenantId, Guid permissionId, CancellationToken ct)
    {
        return await _context.TenantPermissions
            .AsNoTracking()
            .AnyAsync(tp => tp.TenantId == tenantId && tp.PermissionId == permissionId, ct);
    }
}

