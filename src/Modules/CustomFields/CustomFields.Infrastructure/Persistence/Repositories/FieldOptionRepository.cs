using Core.Infrastructure.Persistence;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Infrastructure.Persistence.Repositories;

/// <summary>
/// FieldOption repository implementation (Wave 1 Step 1.2).
/// </summary>
public class FieldOptionRepository : Repository<FieldOption, Guid>, IFieldOptionRepository
{
    public FieldOptionRepository(CustomFieldsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<FieldOption>> GetByVersionIdsAsync(
        IReadOnlyCollection<Guid> fieldVersionIds,
        CancellationToken ct = default
    )
    {
        return await AsNoTrackingIgnoreFilters()
            .Where(o => fieldVersionIds.Contains(o.FieldVersionId))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Guid>> GetIdsByVersionIdsIncludingDeletedAsync(
        IReadOnlyCollection<Guid> fieldVersionIds,
        CancellationToken ct = default
    )
    {
        if (fieldVersionIds.Count == 0)
        {
            return Array.Empty<Guid>();
        }

        // DbSet directly: every base helper appends !IsDeleted, which is what this skips.
        // IgnoreQueryFilters is NOT called, so the tenant filter still applies.
        return await DbSet
            .AsNoTracking()
            .Where(o => fieldVersionIds.Contains(o.FieldVersionId))
            .Select(o => o.Id)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<FieldOption>> GetForReconciliationByTenantIgnoringFilterAsync(
        Guid tenantId,
        int maxRows,
        CancellationToken ct = default
    )
    {
        if (maxRows <= 0)
        {
            return Array.Empty<FieldOption>();
        }

        return await AsNoTrackingIgnoreFilters()
            .Where(o => !o.IsDeleted && (o.TenantId == tenantId || o.TenantId == null))
            .OrderBy(o => o.Id)
            .Take(maxRows)
            .ToListAsync(ct);
    }
}
