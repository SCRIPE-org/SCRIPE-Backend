using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

public class PermissionRepository : Repository<Permission, Guid>, IPermissionRepository
{
    public PermissionRepository(IdentityDbContext context) : base(context) { }

    public async Task<Permission?> GetByCodeAsync(string resource, string action, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(p => p.Resource == resource && p.Action == action, ct);
    }

    public async Task<IReadOnlyList<Permission>> GetByCategoryAsync(string category, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Where(p => p.Category == category)
            .OrderBy(p => p.DisplayOrder)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Permission>> GetByRoleIdAsync(Guid roleId, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Where(p => p.RolePermissions.Any(rp => rp.RoleId == roleId))
            .ToListAsync(ct);
    }
}
