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
            .FirstOrDefaultAsync(a => a.Id == id, ct);
    }

    public async Task<(IReadOnlyList<Admin> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking();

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
}
