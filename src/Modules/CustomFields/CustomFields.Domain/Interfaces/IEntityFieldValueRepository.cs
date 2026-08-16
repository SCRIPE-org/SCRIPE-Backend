using Core.Domain.Abstractions;
using CustomFields.Domain.Entities;

namespace CustomFields.Domain.Interfaces;

using Entity = Entities.EntityFieldValue;

/// <summary>
/// EntityFieldValue repository interface (Wave 1 Step 1.3, design spec §8).
/// </summary>
public interface IEntityFieldValueRepository : IRepository<Entity, Guid>
{
    /// <summary>
    /// All stored values for one owner record, tracked (not AsNoTracking) --
    /// SaveEntityCustomFieldValuesCommandHandler's dual-write mutates these
    /// rows in place on the same DbContext instance, mirroring exactly how
    /// ICustomFieldValueRepository.GetByOwnerAsync is already used for the
    /// old shape. Joined to the old shape by Id -- see this plan's Global
    /// Constraint C3 for why no separate tenant/definition tie-break lookup
    /// is needed here.
    /// </summary>
    Task<IReadOnlyList<Entity>> GetByOwnerAsync(
        string entityTypeKey,
        Guid ownerId,
        CancellationToken ct = default);

    /// <summary>
    /// All stored values for a page's worth of owner records in one query --
    /// same bulk shape as ICustomFieldValueRepository.GetByOwnersAsync, so the
    /// bulk read cutover (Wave 1 Step 1.4) can swap the value source with no
    /// change to the caller's grouping/tie-break logic. Tracked (not
    /// AsNoTracking) for consistency with GetByOwnerAsync -- callers that only
    /// read never call SaveChanges, so tracking overhead here is the same
    /// non-issue it already is for the single-owner method.
    /// </summary>
    Task<IReadOnlyList<Entity>> GetByOwnersAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> ownerIds,
        CancellationToken ct = default);

    /// <summary>
    /// Every EntityFieldValue.Id currently in the table, across ALL tenants
    /// (IgnoreQueryFilters -- a deliberate cross-tenant sweep, same
    /// reasoning as IFieldDefinitionRepository.GetAllIdsIgnoringTenantAsync
    /// from Step 1.2). Used as the historical value-backfill's sole
    /// idempotency check (Task 6) -- EntityFieldValue.Id is the source
    /// CustomFieldValue.Id reused verbatim, so a re-run skips any source
    /// row whose id already appears here.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetAllIdsIgnoringTenantAsync(CancellationToken ct = default);
}
