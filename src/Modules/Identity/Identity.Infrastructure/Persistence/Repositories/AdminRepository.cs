using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

public class AdminRepository : Repository<Admin, Guid>, IAdminRepository
{
    public AdminRepository(IdentityDbContext context) : base(context) { }

    public async Task<Admin?> GetByUsernameAsync(string username, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(a => a.Username == username, ct);
    }

    public async Task<Admin?> GetByEmailAsync(string email, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(a => a.Email == email, ct);
    }

    public async Task<bool> UsernameExistsAsync(string username, Guid? excludeId = null, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .AnyAsync(a => a.Username == username && (!excludeId.HasValue || a.Id != excludeId.Value), ct);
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
}
