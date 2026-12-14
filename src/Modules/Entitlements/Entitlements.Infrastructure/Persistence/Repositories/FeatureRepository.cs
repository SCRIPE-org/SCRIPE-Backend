using System.Linq.Expressions;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Entitlements.Domain.Interfaces;
using Entitlements.Domain.Specifications;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

using Entity = Entitlements.Domain.Entities.Feature;

/// <summary>
/// Feature repository implementation
/// </summary>
public class FeatureRepository : Repository<Entity, Guid>, IFeatureRepository
{
    public FeatureRepository(EntitlementsDbContext context)
        : base(context) { }

    public async Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking().Where(new NotDeletedSpec<Entity>());

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new FeatureSearchSpec(search));
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(e => e.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<(
        IReadOnlyList<TResult> Items,
        int TotalCount
    )> GetProjectedPagedAsync<TResult>(
        int page,
        int pageSize,
        string? search,
        Expression<Func<Entity, TResult>> selector,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking().Where(f => !f.IsDeleted);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search}%";
            query = query.Where(f =>
                EF.Functions.Like(f.Name, pattern) || EF.Functions.Like(f.DisplayNameEn, pattern)
            );
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderBy(f => f.SortOrder)
            .ThenBy(f => f.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(selector)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<bool> NameExistsAsync(
        string name,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        // No !IsDeleted filter: the DB unique index on Name (FeatureConfiguration) has no
        // filter either, so it applies to soft-deleted rows too — matching here avoids a
        // DbUpdateException on insert when a name collides with a soft-deleted Feature.
        return await AsNoTracking()
            .AnyAsync(e => e.Name == name && (!excludeId.HasValue || e.Id != excludeId.Value), ct);
    }

    public async Task<Entity?> GetByNameAsync(string name, CancellationToken ct = default)
    {
        return await AsNoTracking().FirstOrDefaultAsync(e => e.Name == name && !e.IsDeleted, ct);
    }

    public async Task<IReadOnlyList<Entity>> GetByModuleAsync(
        string module,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(e => e.Module == module && !e.IsDeleted)
            .OrderBy(e => e.Name)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Entity>> GetAllActiveAsync(CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Where(e => !e.IsDeleted)
            .OrderBy(e => e.SortOrder)
            .ToListAsync(ct);
    }
}
