using Core.Infrastructure.Persistence;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Infrastructure.Persistence.Repositories;

/// <summary>
/// FieldGroup repository implementation (Wave 5 row 5.2).
/// </summary>
public class FieldGroupRepository : Repository<FieldGroup, Guid>, IFieldGroupRepository
{
    public FieldGroupRepository(CustomFieldsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<FieldGroup>> GetByEntityTypeAsync(
        string entityTypeKey,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .Where(g => g.EntityTypeKey == entityTypeKey)
            .OrderBy(g => g.SortOrder)
            .ThenBy(g => g.LabelEn)
            .ToListAsync(ct);
    }

    public async Task<bool> StableKeyExistsAsync(
        string entityTypeKey,
        string stableKey,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        // DbSet directly, NOT the base AsNoTracking() helper: that helper appends Where(!IsDeleted),
        // which is precisely the exclusion this check must not have -- see the interface doc. The
        // tenant global filter still applies, which is what makes a tenant's key independent of
        // another tenant's.
        return await DbSet
            .AsNoTracking()
            .AnyAsync(
                g =>
                    g.EntityTypeKey == entityTypeKey
                    && g.StableKey == stableKey
                    && (!excludeId.HasValue || g.Id != excludeId.Value),
                ct
            );
    }

    public async Task<IReadOnlyList<FieldGroup>> GetByEntityTypeIncludingDeletedAsync(
        string entityTypeKey,
        CancellationToken ct = default
    )
    {
        return await DbSet
            .AsNoTracking()
            .Where(g => g.EntityTypeKey == entityTypeKey)
            .OrderBy(g => g.SortOrder)
            .ThenBy(g => g.StableKey)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<FieldGroup>> GetAllIgnoringTenantIncludingDeletedAsync(
        CancellationToken ct = default
    )
    {
        // IgnoreQueryFilters: the backfill has to assign a key to EVERY row in the table, including
        // other tenants' and platform-global ones. A tenant-filtered sweep would leave rows with a
        // null key that the contract migration then cannot make non-nullable.
        //
        // Ordered deterministically so the backfill is idempotent and two environments starting from
        // the same data produce the same keys.
        return await DbSet
            .IgnoreQueryFilters()
            .AsNoTracking()
            .OrderBy(g => g.CreatedAt)
            .ThenBy(g => g.Id)
            .ToListAsync(ct);
    }
}
