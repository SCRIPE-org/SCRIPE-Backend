using Core.Infrastructure.Persistence;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Infrastructure.Persistence.Repositories;

using Entity = CustomFields.Domain.Entities.EntityFieldValue;

/// <summary>
/// EntityFieldValue repository implementation (Wave 1 Step 1.3).
/// </summary>
public class EntityFieldValueRepository : Repository<Entity, Guid>, IEntityFieldValueRepository
{
    public EntityFieldValueRepository(CustomFieldsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<Entity>> GetByOwnerAsync(
        string entityTypeKey,
        Guid ownerId,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .Where(v => v.EntityTypeKey == entityTypeKey && v.OwnerEntityId == ownerId)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Entity>> GetByOwnersAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> ownerIds,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .Where(v =>
                v.EntityTypeKey == entityTypeKey
                && ownerIds.Contains(v.OwnerEntityId)
                && !v.IsDeleted
            )
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Entity>> GetByOwnersIgnoringTenantAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> ownerIds,
        CancellationToken ct = default
    )
    {
        return await AsQueryableIgnoreFilters()
            .Where(v => v.EntityTypeKey == entityTypeKey && ownerIds.Contains(v.OwnerEntityId))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Guid>> GetAllIdsIgnoringTenantAsync(
        CancellationToken ct = default
    )
    {
        return await AsNoTrackingIgnoreFilters().Select(v => v.Id).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Entity>> GetPageByDefinitionIgnoringTenantAsync(
        Guid fieldDefinitionId,
        int skip,
        int take,
        CancellationToken ct = default
    )
    {
        // AsQueryableIgnoreFilters, NOT AsNoTrackingIgnoreFilters: the caller converts these rows in
        // place, so they must be tracked. IgnoreQueryFilters drops the TENANT filter only -- the
        // !IsDeleted exclusion is an explicit LINQ clause in the base repository, not a global filter,
        // so soft-deleted rows stay excluded here.
        return await AsQueryableIgnoreFilters()
            .Where(v => v.FieldDefinitionId == fieldDefinitionId)
            .OrderBy(v => v.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(ct);
    }

    public Task<Entity?> GetByIdIgnoringTenantAsync(Guid id, CancellationToken ct = default)
    {
        // AsQueryableIgnoreFilters for the same two reasons GetPageByDefinitionIgnoringTenantAsync
        // uses it: the caller mutates the row in place so it must be TRACKED, and IgnoreQueryFilters
        // drops the TENANT filter only -- !IsDeleted is an explicit LINQ clause in the base
        // repository rather than a global filter, so soft-deleted rows stay excluded below.
        return AsQueryableIgnoreFilters()
            .Where(v => !v.IsDeleted)
            .FirstOrDefaultAsync(v => v.Id == id, ct);
    }

    public async Task<int> CountByDefinitionIgnoringTenantAsync(
        Guid fieldDefinitionId,
        CancellationToken ct = default
    )
    {
        return await AsNoTrackingIgnoreFilters()
            .CountAsync(v => v.FieldDefinitionId == fieldDefinitionId, ct);
    }

    public Task<IReadOnlyList<FieldUsageByEntityType>> CountByEntityTypeForDefinitionAsync(
        Guid fieldDefinitionId,
        CancellationToken ct = default
    ) =>
        // AsNoTracking() carries the base helper's !IsDeleted exclusion AND the global tenant
        // filter, which is exactly what a tenant-scoped usage count wants.
        CountByEntityTypeAsync(AsNoTracking(), fieldDefinitionId, ct);

    public Task<
        IReadOnlyList<FieldUsageByEntityType>
    > CountByEntityTypeForDefinitionIgnoringTenantAsync(
        Guid fieldDefinitionId,
        CancellationToken ct = default
    ) =>
        // AsNoTrackingIgnoreFilters() drops the tenant filter and keeps !IsDeleted. Correct ONLY
        // for a platform-owned definition, whose values belong to tenants while the definition
        // belongs to none -- see the interface doc for why a tenant-scoped count is wrong there.
        CountByEntityTypeAsync(AsNoTrackingIgnoreFilters(), fieldDefinitionId, ct);

    private static async Task<IReadOnlyList<FieldUsageByEntityType>> CountByEntityTypeAsync(
        IQueryable<Entity> source,
        Guid fieldDefinitionId,
        CancellationToken ct
    )
    {
        // Grouped into an anonymous type first, then mapped in memory -- the same shape
        // AuditLogRepository's aggregates use, because Oracle's provider translates that and does
        // not translate a GroupBy projecting straight into a record constructor.
        var rows = await source
            .Where(v => v.FieldDefinitionId == fieldDefinitionId)
            .GroupBy(v => v.EntityTypeKey)
            .Select(g => new { EntityTypeKey = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        return rows.Select(r => new FieldUsageByEntityType(r.EntityTypeKey, r.Count))
            .OrderByDescending(r => r.Count)
            .ThenBy(r => r.EntityTypeKey, StringComparer.Ordinal)
            .ToArray();
    }

    public async Task<int> CountDistinctTenantsForDefinitionIgnoringTenantAsync(
        Guid fieldDefinitionId,
        CancellationToken ct = default
    )
    {
        // Distinct TENANT IDS counted, never returned. Null tenant ids are excluded rather than
        // counted as a tenant -- a null-tenant value row belongs to the platform, not to an
        // organisation, so including it would overstate how many tenants a delete would affect.
        return await AsNoTrackingIgnoreFilters()
            .Where(v => v.FieldDefinitionId == fieldDefinitionId && v.TenantId != null)
            .Select(v => v.TenantId)
            .Distinct()
            .CountAsync(ct);
    }

    public async Task<IReadOnlyList<Entity>> GetDateValueBatchForMigrationIgnoringTenantAsync(
        IReadOnlyCollection<Guid> dateVersionIds,
        IReadOnlyCollection<Guid> excludedIds,
        int batchSize,
        CancellationToken ct = default
    )
    {
        if (dateVersionIds.Count == 0 || batchSize <= 0)
        {
            return Array.Empty<Entity>();
        }

        var query = AsNoTrackingIgnoreFilters()
            .Where(v =>
                dateVersionIds.Contains(v.FieldVersionId)
                && v.ValueDate != null
                && v.ValueDateOnly == null
            );

        if (excludedIds.Count > 0)
        {
            query = query.Where(v => !excludedIds.Contains(v.Id));
        }

        return await query.OrderBy(v => v.Id).Take(batchSize).ToListAsync(ct);
    }

    public async Task<DateValueStampBatchResult> StampDateOnlyConditionallyAsync(
        IReadOnlyList<DateValueStampCandidate> candidates,
        CancellationToken ct = default
    )
    {
        if (candidates.Count == 0)
        {
            return new DateValueStampBatchResult(0, Array.Empty<Guid>());
        }

        if (!Context.Database.IsRelational())
        {
            var candidateIds = candidates.Select(c => c.RowId).Distinct().ToArray();
            var tracked = await AsQueryableIgnoreFilters()
                .Where(v => candidateIds.Contains(v.Id))
                .ToDictionaryAsync(v => v.Id, ct);

            var moved = 0;
            var skipped = new List<Guid>();
            foreach (var candidate in candidates)
            {
                var expectedUtc = DateValueMigrationHelper.EnsureUtc(
                    candidate.ExpectedValueDateUtc
                );
                if (
                    tracked.TryGetValue(candidate.RowId, out var row)
                    && row.ValueDate == expectedUtc
                    && row.ValueDateOnly == null
                )
                {
                    row.ValueDateOnly = candidate.NewValueDateOnly;
                    moved++;
                }
                else
                {
                    skipped.Add(candidate.RowId);
                }
            }

            if (moved > 0)
            {
                await Context.SaveChangesAsync(ct);
            }

            return new DateValueStampBatchResult(moved, skipped);
        }

        var utcNow = DateTime.UtcNow;
        return await DateValueMigrationHelper.StampRelationalAsync(
            Context,
            candidates,
            (ids, expectedUtc, newDateOnly, token) =>
                AsQueryableIgnoreFilters()
                    .Where(v =>
                        ids.Contains(v.Id)
                        && !v.IsDeleted
                        && v.ValueDate == expectedUtc
                        && v.ValueDateOnly == null
                    )
                    .ExecuteUpdateAsync(
                        s =>
                            s.SetProperty(v => v.ValueDateOnly, newDateOnly)
                                .SetProperty(v => v.ModifiedAt, utcNow),
                        token
                    ),
            async (ids, token) =>
                await AsNoTrackingIgnoreFilters()
                    .Where(v => ids.Contains(v.Id) && !v.IsDeleted && v.ValueDateOnly == null)
                    .Select(v => v.Id)
                    .ToListAsync(token),
            ct
        );
    }

    public async Task<IReadOnlyList<Entity>> GetForReconciliationIgnoringTenantAsync(
        string? entityTypeKey,
        Guid? tenantId,
        int maxRows,
        CancellationToken ct = default
    )
    {
        if (maxRows <= 0)
        {
            return Array.Empty<Entity>();
        }

        var query = AsNoTrackingIgnoreFilters().Where(v => !v.IsDeleted);

        if (entityTypeKey is not null)
        {
            query = query.Where(v => v.EntityTypeKey == entityTypeKey);
        }

        if (tenantId is { } targetTenantId)
        {
            query = query.Where(v => v.TenantId == targetTenantId || v.TenantId == null);
        }

        return await query.OrderBy(v => v.Id).Take(maxRows).ToListAsync(ct);
    }
}
