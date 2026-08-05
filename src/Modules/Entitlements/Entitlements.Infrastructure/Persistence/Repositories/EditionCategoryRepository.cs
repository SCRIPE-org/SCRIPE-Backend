
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Edition Category Repository component within the identity, billing, or system layers.
/// </summary>
public class EditionCategoryRepository : Repository<EditionCategory, Guid>, IEditionCategoryRepository
{
    public EditionCategoryRepository(EntitlementsDbContext context)
        : base(context) { }

    public async Task<(IReadOnlyList<EditionCategory> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default)
    {
        var query = AsNoTracking().Where(new NotDeletedSpec<EditionCategory>());

        if (!string.IsNullOrEmpty(search))
        {
            var pattern = $"%{search}%";
            query = query.Where(c =>
                EF.Functions.Like(c.Name, pattern)
                || EF.Functions.Like(c.DisplayNameEn, pattern)
                || (c.DisplayNameAr != null && EF.Functions.Like(c.DisplayNameAr, pattern))
            );
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.DisplayNameEn)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<bool> NameExistsAsync(
        string name,
        Guid? excludeId = null,
        CancellationToken ct = default)
    {
        // No !IsDeleted filter: the DB unique index on Name (EditionCategoryConfiguration)
        // has no filter either, so it applies to soft-deleted rows too — matching here
        // avoids a DbUpdateException on insert when a name collides with a soft-deleted row.
        return await AsNoTracking()
            .AnyAsync(
                c => c.Name == name
                && (!excludeId.HasValue || c.Id != excludeId.Value),
                ct
            );
    }

    public async Task<EditionCategory?> GetByNameAsync(string name, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(c => c.Name == name && !c.IsDeleted, ct);
    }
}
