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

    /// <inheritdoc />
    public async Task<int> CascadeRestoreTenantChildrenAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var totalRestored = 0;

        // 1. Restore all soft-deleted admins belonging to this tenant
        var adminsRestored = await _context
            .Admins.IgnoreQueryFilters()
            .Where(a => a.IsDeleted && a.TenantId == tenantId)
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(a => a.IsDeleted, false)
                        .SetProperty(a => a.DeletedAt, (DateTime?)null)
                        .SetProperty(a => a.DeletedBy, (Guid?)null),
                ct
            );
        totalRestored += adminsRestored;

        // 2. Restore all soft-deleted roles belonging to this tenant
        var rolesRestored = await _context
            .Roles.IgnoreQueryFilters()
            .Where(r => r.IsDeleted && r.TenantId == tenantId)
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(r => r.IsDeleted, false)
                        .SetProperty(r => r.DeletedAt, (DateTime?)null)
                        .SetProperty(r => r.DeletedBy, (Guid?)null),
                ct
            );
        totalRestored += rolesRestored;

        // 3. Restore all soft-deleted users belonging to this tenant
        var usersRestored = await _context
            .Users.IgnoreQueryFilters()
            .Where(u => u.IsDeleted && u.TenantId == tenantId)
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(u => u.IsDeleted, false)
                        .SetProperty(u => u.DeletedAt, (DateTime?)null)
                        .SetProperty(u => u.DeletedBy, (Guid?)null),
                ct
            );
        totalRestored += usersRestored;

        // 4. Re-apply guardian protection flags on restored roles
        // Restore super admin role flags (identified by Code pattern "TENANT_SUPER_ADMIN" or IsTenantSuperAdmin was cleared)
        // Since we can't know original values, look for roles with specific codes
        await _context
            .Roles.IgnoreQueryFilters()
            .Where(r => !r.IsDeleted && r.TenantId == tenantId)
            .Where(r => r.Code.Contains("SUPER_ADMIN") || r.Code.Contains("super_admin"))
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(r => r.IsPermissionLocked, true)
                        .SetProperty(r => r.IsTenantSuperAdmin, true)
                        .SetProperty(r => r.IsDeletable, false),
                ct
            );

        // Re-apply default role flags
        await _context
            .Roles.IgnoreQueryFilters()
            .Where(r => !r.IsDeleted && r.TenantId == tenantId)
            .Where(r => r.Code.Contains("DEFAULT") || r.Code.Contains("default"))
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(r => r.IsDefaultRole, true)
                        .SetProperty(r => r.IsDeletable, false),
                ct
            );

        return totalRestored;
    }
}
