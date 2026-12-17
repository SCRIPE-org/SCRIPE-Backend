using Core.Domain.Abstractions;
using CustomFields.Domain.Entities;

namespace CustomFields.Domain.Interfaces;

/// <summary>
/// FieldVersion repository interface (Wave 1 Step 1.2/1.3, design spec §8).
/// </summary>
public interface IFieldVersionRepository : IRepository<FieldVersion, Guid>
{
    /// <summary>
    /// Every FieldVersion whose FieldDefinitionId is in the given set,
    /// across ALL tenants (IgnoreQueryFilters -- callers already know which
    /// tenant's rows they want from the FieldDefinitionId set itself, same
    /// reasoning as every other cross-tenant read in this module). Loaded
    /// ONCE per caller, in bulk -- never call this per-definition inside a
    /// loop (Wave 1 Step 1.3's SaveEntityCustomFieldValuesCommandHandler
    /// loads every active definition's version in a single request-scoped
    /// call before its per-definition loop starts).
    /// </summary>
    Task<IReadOnlyList<FieldVersion>> GetByDefinitionIdsAsync(
        IReadOnlyCollection<Guid> fieldDefinitionIds,
        CancellationToken ct = default
    );

    /// <summary>
    /// Ids of every version belonging to one definition, including soft-deleted ones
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
    Task<IReadOnlyList<Guid>> GetIdsByDefinitionIdIncludingDeletedAsync(
        Guid fieldDefinitionId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Attaches <paramref name="version"/> cleanly if untracked, preserves its loaded
    /// <see cref="FieldVersion.ConcurrencyStamp"/> as the optimistic concurrency original value,
    /// updates <see cref="FieldVersion.ValueType"/> to <paramref name="newValueType"/>, and rotates
    /// <see cref="FieldVersion.ConcurrencyStamp"/>.
    /// </summary>
    void UpdateValueTypeWithConcurrencyToken(
        FieldVersion version,
        Enums.CustomFieldValueType newValueType
    );
}
