using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

public class RoleRepository : Repository<Role, Guid>, IRoleRepository
{
    public RoleRepository(IdentityDbContext context) : base(context) { }

    public async Task<Role?> GetByCodeAsync(string code, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(r => r.Code == code, ct);
    }

    public async Task<Role?> GetWithPermissionsAsync(Guid id, CancellationToken ct = default)
    {
        return await AsQueryable()
            .Include(r => r.RolePermissions)
                .ThenInclude(rp => rp.Permission)
            .FirstOrDefaultAsync(r => r.Id == id, ct);
    }

    public async Task<IReadOnlyList<Role>> GetBySiteAsync(Guid? siteId, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Where(r => r.SiteId == siteId)
            .ToListAsync(ct);
    }

    public async Task<bool> CodeExistsAsync(string code, Guid? excludeId = null, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .AnyAsync(r => r.Code == code && (!excludeId.HasValue || r.Id != excludeId.Value), ct);
    }
}
