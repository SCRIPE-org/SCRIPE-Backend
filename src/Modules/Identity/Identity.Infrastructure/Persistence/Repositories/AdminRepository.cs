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
        return await AsNoTracking().FirstOrDefaultAsync(a => a.Username == username, ct);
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
            .Include(a => a.AdminRoles)
            .ThenInclude(ar => ar.Role)
            .ThenInclude(r => r.RolePermissions)
            .ThenInclude(rp => rp.Permission)
            .Include(a => a.AdminRoles)
            .ThenInclude(ar => ar.Tenant)
            .FirstOrDefaultAsync(a => a.Id == id, ct);
    }

    public async Task<(IReadOnlyList<Admin> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking()
            .Include(a => a.AdminRoles)
            .ThenInclude(ar => ar.Tenant)
            .AsQueryable();

        // Apply tenant filtering if specified
        // accessibleTenantIds = null means no restriction (super admin)
        // accessibleTenantIds = empty means no access
        if (accessibleTenantIds != null)
        {
            if (accessibleTenantIds.Count == 0)
            {
                // No accessible tenants = return empty
                return (Array.Empty<Admin>(), 0);
            }
            
            // Filter admins who have at least one role in accessible tenants
            query = query.Where(a => 
                a.AdminRoles.Any(ar => 
                    ar.TenantId == null || // Global roles
                    accessibleTenantIds.Contains(ar.TenantId.Value)
                )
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
}
