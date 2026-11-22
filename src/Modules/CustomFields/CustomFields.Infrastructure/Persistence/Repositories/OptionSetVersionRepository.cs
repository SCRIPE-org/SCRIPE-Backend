using Core.Infrastructure.Persistence;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Infrastructure.Persistence.Repositories;

/// <summary>
/// OptionSetVersion repository implementation (P-4).
/// </summary>
public class OptionSetVersionRepository
    : Repository<OptionSetVersion, Guid>,
        IOptionSetVersionRepository
{
    public OptionSetVersionRepository(CustomFieldsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<OptionSetVersion>> GetBySetIdAsync(
        Guid optionSetId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(v => v.OptionSetId == optionSetId)
            .OrderByDescending(v => v.VersionNumber)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<OptionSetVersion>> GetBySetIdsAsync(
        IReadOnlyCollection<Guid> optionSetIds,
        CancellationToken ct = default
    )
    {
        if (optionSetIds.Count == 0)
        {
            return Array.Empty<OptionSetVersion>();
        }

        return await AsNoTracking()
            .Where(v => optionSetIds.Contains(v.OptionSetId))
            .OrderByDescending(v => v.VersionNumber)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<OptionSetVersion>> GetPublishedBySetIdAsync(
        Guid optionSetId,
        CancellationToken ct = default
    )
    {
        // TRACKED (AsQueryable, not AsNoTracking): the publish handler demotes these rows in the
        // same SaveChanges that promotes the new one, and each carries a concurrency token whose
        // ORIGINAL value has to be the value that was read. A no-tracking read re-attached with
        // Update() would send the current value as the original and defeat the token.
        return await AsQueryable()
            .Where(v =>
                v.OptionSetId == optionSetId
                && v.Status == Domain.Enums.FieldVersionStatus.Published
            )
            .OrderBy(v => v.VersionNumber)
            .ToListAsync(ct);
    }

    public async Task<int> GetMaxVersionNumberAsync(
        Guid optionSetId,
        CancellationToken ct = default
    )
    {
        // DbSet directly: every base helper appends !IsDeleted, and a soft-deleted version still
        // occupies its number in the unfiltered (OptionSetId, VersionNumber) unique index.
        var numbers = await DbSet
            .AsNoTracking()
            .Where(v => v.OptionSetId == optionSetId)
            .Select(v => v.VersionNumber)
            .ToListAsync(ct);

        // Max() in-process rather than MaxAsync(): the set has a handful of versions, and an empty
        // sequence has to mean 0 rather than throw or come back as a provider-specific null.
        return numbers.Count == 0 ? 0 : numbers.Max();
    }

    public async Task<int> CountBoundFieldVersionsIgnoringTenantAsync(
        Guid optionSetId,
        CancellationToken ct = default
    )
    {
        // IgnoreQueryFilters: a platform-owned set is bound by other tenants' fields, and a
        // tenant-filtered count would return zero for the very caller most likely to delete it.
        // See the interface doc.
        var versionIds = await Context
            .Set<OptionSetVersion>()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(v => v.OptionSetId == optionSetId)
            .Select(v => v.Id)
            .ToListAsync(ct);

        if (versionIds.Count == 0)
        {
            return 0;
        }

        return await Context
            .Set<FieldVersion>()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(fv =>
                !fv.IsDeleted
                && fv.OptionSetVersionId.HasValue
                && versionIds.Contains(fv.OptionSetVersionId.Value)
            )
            .CountAsync(ct);
    }
}
