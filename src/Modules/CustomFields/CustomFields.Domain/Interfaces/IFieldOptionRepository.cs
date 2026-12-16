using Core.Domain.Abstractions;
using CustomFields.Domain.Entities;

namespace CustomFields.Domain.Interfaces;

/// <summary>
/// FieldOption repository interface (Wave 1 Step 1.2/1.3, design spec §8).
/// </summary>
public interface IFieldOptionRepository : IRepository<FieldOption, Guid>
{
    /// <summary>
    /// Every FieldOption whose FieldVersionId is in the given set, across
    /// ALL tenants. FieldOption's only index is (FieldVersionId, Key) --
    /// LabelEn is unindexed, so label matching happens in-process against
    /// this bulk-loaded set, never as a per-label query. Loaded ONCE per
    /// caller, same reasoning as IFieldVersionRepository.GetByDefinitionIdsAsync.
    /// </summary>
    Task<IReadOnlyList<FieldOption>> GetByVersionIdsAsync(
        IReadOnlyCollection<Guid> fieldVersionIds,
        CancellationToken ct = default
    );

    /// <summary>
    /// Ids of every option belonging to the given versions, including soft-deleted ones
    /// (Wave 6 row 6.6).
    ///
    /// <para>
    /// Ids only, and soft-deleted rows INCLUDED — a change history has to be able to show the row
    /// that was removed, which is exactly the row every base-repository helper filters out. Nothing
    /// but the ids is needed: the audit trail already holds what changed, so materialising the
    /// entities would be wasted work.
    /// </para>
    ///
    /// <para>
    /// The tenant query filter is deliberately LEFT ON, unlike the sibling
    /// <c>GetByVersionIdsAsync</c>/<c>GetByDefinitionIdsAsync</c> reads that call
    /// <c>AsNoTrackingIgnoreFilters()</c>. Those serve platform-wide backfills; this serves a
    /// caller-supplied id on a read path.
    /// </para>
    /// </summary>
    Task<IReadOnlyList<Guid>> GetIdsByVersionIdsIncludingDeletedAsync(
        IReadOnlyCollection<Guid> fieldVersionIds,
        CancellationToken ct = default
    );

    /// <summary>
    /// Loads a capped no-tracking batch of live <see cref="FieldOption"/> rows belonging to
    /// <paramref name="tenantId"/> or platform-global (<c>null</c> tenant) for reconciliation
    /// fallback when no field versions are present.
    /// </summary>
    Task<IReadOnlyList<FieldOption>> GetForReconciliationByTenantIgnoringFilterAsync(
        Guid tenantId,
        int maxRows,
        CancellationToken ct = default
    );
}
