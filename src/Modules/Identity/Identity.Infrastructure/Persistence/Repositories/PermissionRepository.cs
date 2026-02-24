using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

public class PermissionRepository : Repository<Permission, Guid>, IPermissionRepository
{
    public PermissionRepository(IdentityDbContext context)
        : base(context) { }

    public async Task<Permission?> GetByCodeAsync(
        string resource,
        string action,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(p => p.Resource == resource && p.Action == action, ct);
    }

    public async Task<IReadOnlyList<Permission>> GetByCategoryAsync(
        string category,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(p => p.Category == category)
            .OrderBy(p => p.DisplayOrder)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Permission>> GetByRoleIdAsync(
        Guid roleId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(p => p.RolePermissions.Any(rp => rp.RoleId == roleId))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Guid>> GetIdsByRequiredModuleAsync(
        string requiredModule,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(p => p.RequiredModule == requiredModule && !p.IsDeleted)
            .Select(p => p.Id)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Guid>> GetAllModuleTaggedIdsAsync(
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(p => p.RequiredModule != null && !p.IsDeleted)
            .Select(p => p.Id)
            .ToListAsync(ct);
    }
}
