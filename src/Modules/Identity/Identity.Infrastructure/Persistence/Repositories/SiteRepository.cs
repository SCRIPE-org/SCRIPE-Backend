using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

public class SiteRepository : Repository<Site, Guid>, ISiteRepository
{
    public SiteRepository(IdentityDbContext context) : base(context) { }

    public async Task<Site?> GetByCodeAsync(string code, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(s => s.Code == code, ct);
    }

    public async Task<IReadOnlyList<Site>> GetChildrenAsync(Guid parentId, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Where(s => s.ParentSiteId == parentId)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Site>> GetDescendantsAsync(Guid siteId, CancellationToken ct = default)
    {
        var site = await GetByIdAsync(siteId, ct);
        if (site == null) return [];

        return await AsNoTracking()
            .Where(s => s.HierarchyPath.Contains($"/{siteId}/") && s.Id != siteId)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Site>> GetAncestorsAsync(Guid siteId, CancellationToken ct = default)
    {
        var site = await GetByIdAsync(siteId, ct);
        if (site == null) return [];

        var ancestorIds = site.HierarchyPath
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Where(id => Guid.TryParse(id, out _) && id != siteId.ToString())
            .Select(Guid.Parse)
            .ToList();

        return await AsNoTracking()
            .Where(s => ancestorIds.Contains(s.Id))
            .ToListAsync(ct);
    }

    public async Task<Site?> GetRootAsync(Guid siteId, CancellationToken ct = default)
    {
        var site = await GetByIdAsync(siteId, ct);
        if (site == null) return null;

        var rootId = site.HierarchyPath
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault();

        if (rootId == null || !Guid.TryParse(rootId, out var parsedRootId))
            return site;

        return await GetByIdAsync(parsedRootId, ct);
    }

    public async Task<bool> CodeExistsAsync(string code, Guid? excludeId = null, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .AnyAsync(s => s.Code == code && (!excludeId.HasValue || s.Id != excludeId.Value), ct);
    }
}
