using Core.Infrastructure.Persistence;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Infrastructure.Persistence.Repositories;

/// <summary>
/// OptionSetItem repository implementation (P-4).
/// </summary>
public class OptionSetItemRepository : Repository<OptionSetItem, Guid>, IOptionSetItemRepository
{
    public OptionSetItemRepository(CustomFieldsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<OptionSetItem>> GetByVersionIdAsync(
        Guid optionSetVersionId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(i => i.OptionSetVersionId == optionSetVersionId)
            .OrderBy(i => i.SortOrder)
            .ThenBy(i => i.Key)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<OptionSetItem>> GetByVersionIdsAsync(
        IReadOnlyCollection<Guid> optionSetVersionIds,
        CancellationToken ct = default
    )
    {
        if (optionSetVersionIds.Count == 0)
        {
            return Array.Empty<OptionSetItem>();
        }

        return await AsNoTracking()
            .Where(i => optionSetVersionIds.Contains(i.OptionSetVersionId))
            .OrderBy(i => i.SortOrder)
            .ThenBy(i => i.Key)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<OptionSetItem>> GetByVersionIdIncludingDeletedAsync(
        Guid optionSetVersionId,
        CancellationToken ct = default
    )
    {
        // DbSet directly and TRACKED: the Draft-edit path both mutates these rows and resurrects
        // soft-deleted ones, and it can only see the row occupying a key if !IsDeleted is not
        // appended. The tenant filter is left on -- the caller has already been checked against the
        // parent set.
        return await DbSet
            .Where(i => i.OptionSetVersionId == optionSetVersionId)
            .OrderBy(i => i.SortOrder)
            .ThenBy(i => i.Key)
            .ToListAsync(ct);
    }
}
