using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

public class AdminRepository : Repository<Admin, Guid>, IAdminRepository
{
    public AdminRepository(IdentityDbContext context)
        : base(context) { }

    public async Task<Admin?> GetByUsernameAsync(string username, CancellationToken ct = default)
    {
        // Do NOT use AsNoTracking here - the login handler needs to update FailedLoginAttempts
        return await AsQueryable().FirstOrDefaultAsync(a => a.Username == username, ct);
    }

    public async Task<bool> UsernameExistsAsync(
        string username,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .AnyAsync(
                a => a.Username == username && (!excludeId.HasValue || a.Id != excludeId.Value),
                ct
            );
    }

    public async Task<Admin?> GetWithRolesAsync(Guid id, CancellationToken ct = default)
    {
        return await AsQueryable()
            .IgnoreQueryFilters()
            .AsSplitQuery() // Prevent Cartesian explosion with multiple collection includes
            .Include(a => a.AdminRoles)
            .ThenInclude(ar => ar.Role)
            .ThenInclude(r => r.RolePermissions)
            .ThenInclude(rp => rp.Permission)
            .Include(a => a.AdminRoles)
            .ThenInclude(ar => ar.Tenant)
            .FirstOrDefaultAsync(a => a.Id == id, ct);
    }

    public async Task<Admin?> GetByIdIgnoreFiltersAsync(Guid id, CancellationToken ct = default)
    {
        // Don't include roles, just get the Admin entity for VALIDATION.
        // Use AsNoTracking because we will update via ExecuteUpdateAsync, NOT via ChangeTracker.
        // This is CRITICAL: without AsNoTracking, modifying any property or collection
        // would cause SaveChanges to attempt an UPDATE, which fails due to Global Filters.
        return await AsQueryable()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == id, ct);
    }

    public async Task<(IReadOnlyList<Admin> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        bool systemAdminsOnly = false,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking()
            .AsSplitQuery() // Prevent Cartesian explosion with multiple collection includes
            .Include(a => a.Tenant)
            .Include(a => a.AdminRoles)
            .ThenInclude(ar => ar.Role) // Needed for RoleNames in AdminListResponse
            .Include(a => a.AdminRoles)
            .ThenInclude(ar => ar.Tenant)
            .AsQueryable();

        // If requesting system admins only (for super admin users)
        if (systemAdminsOnly)
        {
            // Return only admins who are super admins (IsSuperAdmin=true AND TenantId=null)
            query = query.Where(a => a.IsSuperAdmin && a.TenantId == null);
        }
        // Apply tenant filtering based on Admin.TenantId directly
        else if (accessibleTenantIds != null)
        {
            if (accessibleTenantIds.Count == 0)
            {
                // No accessible tenants = return empty
                return (Array.Empty<Admin>(), 0);
            }

            // Filter admins by their direct TenantId
            // Include admins whose TenantId matches one of the accessible tenants
            query = query.Where(a =>
                a.TenantId.HasValue && accessibleTenantIds.Contains(a.TenantId.Value)
            );
        }

        if (!string.IsNullOrEmpty(search))
        {
            var searchLower = search.ToLower();
            query = query.Where(a =>
                a.Username.ToLower().Contains(searchLower)
                || (a.FirstName != null && a.FirstName.ToLower().Contains(searchLower))
                || (a.LastName != null && a.LastName.ToLower().Contains(searchLower))
            );
        }

        if (isActive.HasValue)
        {
            query = query.Where(a => a.IsActive == isActive.Value);
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<int> BulkUpdateStatusAsync(
        IEnumerable<Guid>? ids,
        bool isActive,
        string? search = null,
        bool? currentStatus = null,
        CancellationToken ct = default
    )
    {
        var query = AsQueryable().Where(a => !a.IsDeleted);

        // If specific IDs provided, filter by them
        if (ids != null && ids.Any())
        {
            var idList = ids.ToList();
            query = query.Where(a => idList.Contains(a.Id));
        }
        else
        {
            // Apply search filter when using "Select All"
            if (!string.IsNullOrEmpty(search))
            {
                var searchLower = search.ToLower();
                query = query.Where(a =>
                    a.Username.ToLower().Contains(searchLower)
                    || (a.FirstName != null && a.FirstName.ToLower().Contains(searchLower))
                    || (a.LastName != null && a.LastName.ToLower().Contains(searchLower))
                );
            }

            // Apply current status filter
            if (currentStatus.HasValue)
            {
                query = query.Where(a => a.IsActive == currentStatus.Value);
            }
        }

        // Use ExecuteUpdateAsync for efficient bulk update
        return await query.ExecuteUpdateAsync(
            setters => setters.SetProperty(a => a.IsActive, isActive),
            ct
        );
    }

    public async Task<int> BulkDeleteAsync(
        IEnumerable<Guid>? ids,
        string? search = null,
        bool? isActive = null,
        CancellationToken ct = default
    )
    {
        var query = AsQueryable().Where(a => !a.IsDeleted);

        // If specific IDs provided, filter by them
        if (ids != null && ids.Any())
        {
            var idList = ids.ToList();
            query = query.Where(a => idList.Contains(a.Id));
        }
        else
        {
            // Apply search filter when using "Select All"
            if (!string.IsNullOrEmpty(search))
            {
                var searchLower = search.ToLower();
                query = query.Where(a =>
                    a.Username.ToLower().Contains(searchLower)
                    || (a.FirstName != null && a.FirstName.ToLower().Contains(searchLower))
                    || (a.LastName != null && a.LastName.ToLower().Contains(searchLower))
                );
            }

            // Apply status filter
            if (isActive.HasValue)
            {
                query = query.Where(a => a.IsActive == isActive.Value);
            }
        }

        // Soft delete: Set IsDeleted = true
        return await query.ExecuteUpdateAsync(
            setters => setters.SetProperty(a => a.IsDeleted, true),
            ct
        );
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

        // Only set soft-delete flags. Guardian protection flags (IsProtected, etc.)
        // are preserved so they can be restored if the tenant is un-deleted.
        // The IdentitySoftDeleteCleanupJob.PreCleanupAsync() clears them
        // right before permanent deletion.
        return await AsQueryable()
            .Where(a =>
                !a.IsDeleted && a.TenantId.HasValue && tenantIdList.Contains(a.TenantId.Value)
            )
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(a => a.IsDeleted, true)
                        .SetProperty(a => a.DeletedAt, DateTime.UtcNow)
                        .SetProperty(a => a.DeletedBy, deletedBy),
                ct
            );
    }

    public async Task<int> TransferAdminsFromRoleToRoleAsync(
        Guid fromRoleId,
        Guid toRoleId,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;

        // Get all admin role assignments for the source role
        var adminRoles = await context
            .AdminRoles.Where(ar => ar.RoleId == fromRoleId)
            .ToListAsync(ct);

        if (adminRoles.Count == 0)
            return 0;

        var transferred = 0;
        foreach (var adminRole in adminRoles)
        {
            // Check if admin already has the target role in same tenant
            var hasExisting = await context.AdminRoles.AnyAsync(
                ar =>
                    ar.AdminId == adminRole.AdminId
                    && ar.RoleId == toRoleId
                    && ar.TenantId == adminRole.TenantId,
                ct
            );

            if (!hasExisting)
            {
                // Create new role assignment
                context.AdminRoles.Add(
                    new AdminRole
                    {
                        Id = Guid.NewGuid(),
                        AdminId = adminRole.AdminId,
                        RoleId = toRoleId,
                        TenantId = adminRole.TenantId,
                    }
                );
                transferred++;
            }

            // Remove old assignment
            context.AdminRoles.Remove(adminRole);
        }

        await context.SaveChangesAsync(ct);
        return transferred;
    }

    public async Task<int> CountByTenantIdAsync(Guid tenantId, CancellationToken ct = default)
    {
        return await AsNoTracking().Where(a => a.TenantId == tenantId).CountAsync(ct);
    }

    public async Task<int> CountSystemAdminsAsync(CancellationToken ct = default)
    {
        return await AsNoTracking().Where(a => a.IsSuperAdmin && a.TenantId == null).CountAsync(ct);
    }

    public async Task<int> RemoveAllRolesAsync(Guid adminId, CancellationToken ct = default)
    {
        var context = (IdentityDbContext)Context;

        // Use ExecuteDeleteAsync for a direct database delete, bypassing change tracker.
        // IgnoreQueryFilters ensures we delete roles even if they belong to a different tenant (for System Admins transfer).
        return await context
            .AdminRoles.IgnoreQueryFilters()
            .Where(ar => ar.AdminId == adminId)
            .ExecuteDeleteAsync(ct);
    }

    public async Task<int> UpdateDirectAsync(
        Guid adminId,
        Guid? newTenantId,
        bool isSuperAdmin,
        string newUsername,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .IgnoreQueryFilters()
            .Where(a => a.Id == adminId)
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(a => a.TenantId, newTenantId)
                        .SetProperty(a => a.IsSuperAdmin, isSuperAdmin)
                        .SetProperty(a => a.Username, newUsername)
                        .SetProperty(a => a.ModifiedAt, DateTime.UtcNow),
                ct
            );
    }

    public async Task AddRoleDirectAsync(
        Guid adminId,
        Guid roleId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;

        // Insert AdminRole directly to DbSet, NOT through Admin.AdminRoles navigation property.
        // This avoids any ChangeTracker interaction with the Admin entity.
        var adminRole = new AdminRole
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            RoleId = roleId,
            TenantId = tenantId, // CRITICAL: Set the correct TenantId for the new role!
            CreatedAt = DateTime.UtcNow,
            IsActive = true,
            InheritToChildren = true,
        };

        context.AdminRoles.Add(adminRole);
        await context.SaveChangesAsync(ct);
    }

    public async Task AddRolesDirectAsync(
        IEnumerable<AdminRole> roles,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;
        // Bulk insert AdminRoles directly to DbSet, bypassing navigation properties.
        await context.AdminRoles.AddRangeAsync(roles, ct);
        await context.SaveChangesAsync(ct);
    }

    public async Task<int> RemoveRolesByScopeAsync(
        Guid adminId,
        Guid? scopeTenantId,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;

        var query = context.AdminRoles.IgnoreQueryFilters().Where(ar => ar.AdminId == adminId);

        // Scope Logic:
        // If scopeTenantId is provided (Guid), delete roles for that Tenant.
        // If scopeTenantId is NULL (Global), delete roles where TenantId IS NULL.
        // This ensures rigorous separation of concerns.
        if (scopeTenantId.HasValue)
        {
            query = query.Where(ar => ar.TenantId == scopeTenantId.Value);
        }
        else
        {
            query = query.Where(ar => ar.TenantId == null);
        }

        return await query.ExecuteDeleteAsync(ct);
    }

    public async Task<IReadOnlyList<Admin>> SearchByUsernameAsync(
        string query,
        int maxResults = 10,
        CancellationToken ct = default
    )
    {
        var searchLower = query.ToLower();
        return await AsNoTracking()
            .Where(a =>
                a.IsActive
                && (
                    a.Username.ToLower().Contains(searchLower)
                    || (a.FirstName != null && a.FirstName.ToLower().Contains(searchLower))
                    || (a.LastName != null && a.LastName.ToLower().Contains(searchLower))
                )
            )
            .OrderBy(a => a.Username)
            .Take(maxResults)
            .ToListAsync(ct);
    }
}
