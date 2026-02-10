using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repository for recycle bin operations.
/// Uses IgnoreQueryFilters() to bypass the global soft-delete filter.
/// </summary>
public class RecycleBinRepository : IRecycleBinRepository
{
    private readonly IdentityDbContext _context;

    public RecycleBinRepository(IdentityDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<Tenant>> GetDeletedTenantsAsync(CancellationToken ct = default)
    {
        return await _context
            .Tenants.IgnoreQueryFilters()
            .Where(t => t.IsDeleted)
            .Include(t => t.ParentTenant)
            .OrderByDescending(t => t.DeletedAt)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Admin>> GetDeletedAdminsAsync(CancellationToken ct = default)
    {
        return await _context
            .Admins.IgnoreQueryFilters()
            .Where(a => a.IsDeleted)
            .Include(a => a.Tenant)
            .OrderByDescending(a => a.DeletedAt)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<User>> GetDeletedUsersAsync(CancellationToken ct = default)
    {
        return await _context
            .Users.IgnoreQueryFilters()
            .Where(u => u.IsDeleted)
            .Include(u => u.Tenant)
            .OrderByDescending(u => u.DeletedAt)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Role>> GetDeletedRolesAsync(CancellationToken ct = default)
    {
        return await _context
            .Roles.IgnoreQueryFilters()
            .Where(r => r.IsDeleted)
            .Include(r => r.Tenant)
            .OrderByDescending(r => r.DeletedAt)
            .ToListAsync(ct);
    }

    public async Task<Tenant?> RestoreTenantAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await _context
            .Tenants.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.Id == id && t.IsDeleted, ct);

        if (entity != null)
        {
            entity.IsDeleted = false;
            entity.DeletedAt = null;
            entity.DeletedBy = null;
            await _context.SaveChangesAsync(ct);
        }

        return entity;
    }

    public async Task<Admin?> RestoreAdminAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await _context
            .Admins.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.Id == id && a.IsDeleted, ct);

        if (entity != null)
        {
            entity.IsDeleted = false;
            entity.DeletedAt = null;
            entity.DeletedBy = null;
            await _context.SaveChangesAsync(ct);
        }

        return entity;
    }

    public async Task<User?> RestoreUserAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await _context
            .Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == id && u.IsDeleted, ct);

        if (entity != null)
        {
            entity.IsDeleted = false;
            entity.DeletedAt = null;
            entity.DeletedBy = null;
            await _context.SaveChangesAsync(ct);
        }

        return entity;
    }

    public async Task<Role?> RestoreRoleAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await _context
            .Roles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.Id == id && r.IsDeleted, ct);

        if (entity != null)
        {
            entity.IsDeleted = false;
            entity.DeletedAt = null;
            entity.DeletedBy = null;
            await _context.SaveChangesAsync(ct);
        }

        return entity;
    }
}
