using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

public class TenantRepository : Repository<Tenant, Guid>, ITenantRepository
{
    public TenantRepository(IdentityDbContext context)
        : base(context) { }

    public async Task<Tenant?> GetByCodeAsync(string code, CancellationToken ct = default)
    {
        return await AsNoTracking().FirstOrDefaultAsync(t => t.Code == code, ct);
    }

    public async Task<bool> CodeExistsAsync(
        string code,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .AnyAsync(t => t.Code == code && (!excludeId.HasValue || t.Id != excludeId.Value), ct);
    }

    public async Task<IReadOnlyList<Tenant>> GetChildrenAsync(
        Guid parentId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking().Where(t => t.ParentTenantId == parentId).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Tenant>> GetHierarchyAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var tenant = await GetByIdAsync(tenantId, ct);
        if (tenant == null)
            return [];

        var ancestorIds = tenant
            .HierarchyPath.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Where(id => Guid.TryParse(id, out _) && id != tenantId.ToString())
            .Select(Guid.Parse)
            .ToList();

        return await AsNoTracking().Where(t => ancestorIds.Contains(t.Id)).ToListAsync(ct);
    }
}
