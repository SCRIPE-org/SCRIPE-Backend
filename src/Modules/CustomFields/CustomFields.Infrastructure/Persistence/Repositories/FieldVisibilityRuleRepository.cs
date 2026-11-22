using Core.Infrastructure.Persistence;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Infrastructure.Persistence.Repositories;

/// <summary>
/// FieldVisibilityRule repository implementation (Wave 5 row 5.3).
///
/// Every read here goes through <c>AsNoTracking()</c> / <c>AsQueryable()</c>, never through
/// <c>AsNoTrackingIgnoreFilters()</c>. That is a deliberate departure from the sibling
/// <c>FieldVersionRepository</c> and the reason is in the interface's doc comment — filter-free rule
/// reads are a cross-tenant enforcement leak, not a performance choice.
/// </summary>
public class FieldVisibilityRuleRepository
    : Repository<FieldVisibilityRule, Guid>,
        IFieldVisibilityRuleRepository
{
    public FieldVisibilityRuleRepository(CustomFieldsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<FieldVisibilityRule>> GetByVersionIdsAsync(
        IReadOnlyCollection<Guid> fieldVersionIds,
        CancellationToken ct = default
    )
    {
        // Short-circuit before touching the database. An empty Contains() translates to a
        // `WHERE 1 = 0`-shaped query on some providers and a parameter-less IN () -- which is a syntax
        // error -- on others, and it is the common case: most entity types have no rules at all.
        if (fieldVersionIds is null || fieldVersionIds.Count == 0)
        {
            return [];
        }

        return await AsNoTracking()
            .Where(r => fieldVersionIds.Contains(r.FieldVersionId))
            // Priority then Id, matching the evaluator's own ordering exactly. Priority alone is not a
            // total order (it is a plain int with no uniqueness constraint), so without the Id
            // tie-break two rules sharing a priority would come back in whatever order the provider
            // chose, and diagnostics would be unstable across identical requests.
            .OrderBy(r => r.Priority)
            .ThenBy(r => r.Id)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<FieldVisibilityRule>> GetByVersionIdAsync(
        Guid fieldVersionId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(r => r.FieldVersionId == fieldVersionId)
            .OrderBy(r => r.Priority)
            .ThenBy(r => r.Id)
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
        // IgnoreQueryFilters is NOT called, so the tenant filter still applies -- the same R2c
        // reasoning that keeps GetByVersionIdsAsync off AsNoTrackingIgnoreFilters().
        return await DbSet
            .AsNoTracking()
            .Where(r => fieldVersionIds.Contains(r.FieldVersionId))
            .Select(r => r.Id)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<FieldVisibilityRule>> GetByVersionIdsIgnoringTenantAsync(
        IReadOnlyCollection<Guid> fieldVersionIds,
        CancellationToken ct = default
    )
    {
        if (fieldVersionIds is null || fieldVersionIds.Count == 0)
        {
            return [];
        }

        // AsNoTrackingIgnoreFilters, unlike GetByVersionIdsAsync directly above. The interface explains
        // why at length; the short version is that a rule belongs to the tenant that authored it, so a
        // platform-global field has rules from many tenants and a filtered read would carry only one
        // tenant's forward.
        return await AsNoTrackingIgnoreFilters()
            .Where(r => fieldVersionIds.Contains(r.FieldVersionId))
            .OrderBy(r => r.Priority)
            .ThenBy(r => r.Id)
            .ToListAsync(ct);
    }
}
