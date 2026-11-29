using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using CustomFields.Domain.Interfaces;
using CustomFields.Domain.Specifications;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Infrastructure.Persistence.Repositories;

using Entity = CustomFields.Domain.Entities.CustomField;

/// <summary>
/// CustomField repository implementation. All queries run under the
/// CustomFieldsDbContext global tenant filter, so results are scoped to the
/// active tenant automatically.
/// </summary>
public class CustomFieldRepository : Repository<Entity, Guid>, ICustomFieldRepository
{
    public CustomFieldRepository(CustomFieldsDbContext context)
        : base(context) { }

    public async Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        string? entityTypeKey = null,
        CancellationToken ct = default
    )
    {
        // Clamp paging before Skip/Take. The controller only caps the upper bound of
        // pageSize; an unclamped page<=0 (negative OFFSET) or pageSize<=0 (invalid Take)
        // is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;

        var query = AsNoTracking().Where(new NotDeletedSpec<Entity>());

        if (!string.IsNullOrEmpty(entityTypeKey))
        {
            query = query.Where(e => e.EntityTypeKey == entityTypeKey);
        }

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new CustomFieldSearchSpec(search));
        }

        var totalCount = await query.CountAsync(ct);

        // Definitions render in a stable form order: by entity type, then explicit sort, then key.
        var items = await query
            .OrderBy(e => e.EntityTypeKey)
            .ThenBy(e => e.SortOrder)
            .ThenBy(e => e.Key)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<bool> KeyExistsAsync(
        string entityTypeKey,
        string key,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        // NOTE: this intentionally does NOT filter out soft-deleted rows. The DB
        // unique index on (TenantId, EntityTypeKey, Key) has no HasFilter, so it
        // still counts soft-deleted rows -- excluding them here would let the
        // app-level check pass while SaveChanges then throws a unique-constraint
        // violation. The key only truly frees up once the soft-delete cleanup job
        // purges the row.
        //
        // Deliberately NOT using the base AsNoTracking() helper: it applies
        // Where(!IsDeleted) (Repository<TEntity,TId>.AsNoTracking), which is exactly
        // the exclusion this check must not have. Query DbSet directly instead -- it
        // still runs under the tenant global query filter (applied at the EF model
        // level in CustomFieldsDbContext.ApplyTenantFilters), just without the
        // repository's own extra soft-delete filter.
        return await DbSet
            .AsNoTracking()
            .AnyAsync(
                e =>
                    e.EntityTypeKey == entityTypeKey
                    && e.Key == key
                    && (!excludeId.HasValue || e.Id != excludeId.Value),
                ct
            );
    }

    public async Task<bool> TenantKeyExistsAsync(
        string entityTypeKey,
        string key,
        CancellationToken ct = default
    )
    {
        // Intentional platform-only cross-tenant preflight. Normal read/write
        // paths keep query filters on; this prevents a new global definition
        // from colliding with any existing tenant definition.
        return await DbSet
            .IgnoreQueryFilters()
            .AnyAsync(
                field =>
                    field.TenantId.HasValue
                    && field.EntityTypeKey == entityTypeKey
                    && field.Key == key,
                ct
            );
    }

    public async Task<IReadOnlyList<Entity>> GetActiveByEntityTypeAsync(
        string entityTypeKey,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(e => e.EntityTypeKey == entityTypeKey && e.IsActive)
            .OrderBy(e => e.SortOrder)
            .ThenBy(e => e.Key)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Entity>> GetActiveForTenantOrGlobalAsync(
        string entityTypeKey,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTrackingIgnoreFilters()
            .Where(e =>
                e.EntityTypeKey == entityTypeKey
                && e.IsActive
                && (
                    (tenantId != null && e.TenantId == tenantId)
                    || (e.TenantId == null && e.IsGloballyAvailable)
                )
            )
            .OrderBy(e => e.SortOrder)
            .ThenBy(e => e.Key)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Entity>> GetAllLiveIgnoringTenantAsync(
        CancellationToken ct = default
    )
    {
        return await AsNoTrackingIgnoreFilters().OrderBy(e => e.CreatedAt).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Guid>> GetAllDeletedIdsIgnoringTenantAsync(
        CancellationToken ct = default
    )
    {
        // Deliberately NOT using AsNoTrackingIgnoreFilters() -- that helper's
        // own !IsDeleted exclusion (Repository<TEntity,TId>.AsNoTrackingIgnoreFilters)
        // would return nothing here, since this method wants ONLY the deleted
        // rows. Query DbSet directly with IgnoreQueryFilters() for the
        // cross-tenant sweep, same reasoning KeyExistsAsync already uses for
        // bypassing the base helper.
        return await DbSet
            .IgnoreQueryFilters()
            .Where(e => e.IsDeleted)
            .Select(e => e.Id)
            .ToListAsync(ct);
    }

    public async Task<Entity?> GetByIdIncludingDeletedAsync(Guid id, CancellationToken ct = default)
    {
        // DbSet directly, NOT AsNoTracking() -- that helper appends its own !IsDeleted exclusion,
        // which is precisely what this method exists to skip. IgnoreQueryFilters is NOT called, so
        // the tenant filter still applies.
        return await DbSet.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, ct);
    }

    public async Task<Entity?> GetByIdIgnoringTenantAsync(Guid id, CancellationToken ct = default)
    {
        return await AsQueryableIgnoreFilters().FirstOrDefaultAsync(e => e.Id == id, ct);
    }
}
