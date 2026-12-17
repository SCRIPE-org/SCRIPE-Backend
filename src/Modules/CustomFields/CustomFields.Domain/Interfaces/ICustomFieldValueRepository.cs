using Core.Domain.Abstractions;
using CustomFields.Domain.Entities;

namespace CustomFields.Domain.Interfaces;

using Entity = Entities.CustomFieldValue;

/// <summary>
/// CustomFieldValue repository interface.
/// </summary>
public interface ICustomFieldValueRepository : IRepository<Entity, Guid>
{
    /// <summary>
    /// All stored values for one owner record, tracked (not AsNoTracking) --
    /// SaveEntityCustomFieldValuesCommandHandler mutates these rows in place
    /// on the same DbContext instance rather than calling Update() explicitly.
    /// </summary>
    Task<IReadOnlyList<Entity>> GetByOwnerAsync(
        string entityTypeKey,
        Guid ownerId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Stored values for one owner record ignoring ambient tenant filters, tracked for mutation in-place.
    /// Safe for use during public account setup token flows.
    /// </summary>
    Task<IReadOnlyList<Entity>> GetByOwnerIgnoringTenantAsync(
        string entityTypeKey,
        Guid ownerId,
        CancellationToken ct = default
    );

    /// <summary>
    /// All stored values for a page's worth of owner records in one query --
    /// backs the table-columns bulk read (one call per page, not one per row).
    /// AsNoTracking-equivalent read; callers group by OwnerEntityId themselves,
    /// same TenantId-wins-over-global convention as GetByOwnerAsync's caller.
    /// </summary>
    Task<IReadOnlyList<Entity>> GetByOwnersAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> ownerIds,
        CancellationToken ct = default
    );

    /// <summary>
    /// Stored values for a collection of owner records ignoring ambient tenant filters.
    /// Used for bulk custom field value queries in platform/global scope.
    /// </summary>
    Task<IReadOnlyList<Entity>> GetByOwnersIgnoringTenantAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> ownerIds,
        CancellationToken ct = default
    );

    /// <summary>
    /// How many legacy values one definition holds, tenant-scoped (Wave 6 row 6.3).
    ///
    /// <para>
    /// <c>CustomFieldValue</c> is the pre-Wave-1 table, still dual-written. It is counted separately
    /// from <c>EntityFieldValue</c> rather than summed into it because the two are not guaranteed to
    /// agree — the reconciliation report exists precisely because they can drift — and a gate that
    /// silently summed them would report a number matching neither table.
    /// </para>
    /// </summary>
    Task<int> CountForFieldAsync(Guid customFieldId, CancellationToken ct = default);

    /// <summary>
    /// The same count across every tenant. Only correct for a platform-owned definition — see
    /// <c>IEntityFieldValueRepository.CountByEntityTypeForDefinitionIgnoringTenantAsync</c> for why
    /// a tenant-scoped count is wrong there.
    /// </summary>
    Task<int> CountForFieldIgnoringTenantAsync(Guid customFieldId, CancellationToken ct = default);

    /// <summary>
    /// Every live (not soft-deleted) CustomFieldValue row across ALL tenants, read no-tracking
    /// for cross-tenant backfill sweeps.
    /// </summary>
    Task<IReadOnlyList<Entity>> GetAllLiveIgnoringTenantAsync(CancellationToken ct = default);

    /// <summary>
    /// Loads one tracked cross-tenant batch of unmigrated Date <see cref="CustomFieldValue"/> rows
    /// (with a non-null <c>ValueDate</c> and null <c>ValueDateOnly</c>), excluding <paramref name="excludedIds"/>.
    /// </summary>
    Task<IReadOnlyList<Entity>> GetDateValueBatchForMigrationIgnoringTenantAsync(
        IReadOnlyCollection<Guid> dateDefinitionIds,
        IReadOnlyCollection<Guid> excludedIds,
        int batchSize,
        CancellationToken ct = default
    );

    /// <summary>
    /// Stamps <c>ValueDateOnly</c> conditionally only when the stored row still matches
    /// <see cref="DateValueStampCandidate.ExpectedValueDateUtc"/>, <c>ValueDateOnly</c> is null,
    /// and <c>!IsDeleted</c>, preventing concurrent tenant Date edits from being overwritten.
    /// </summary>
    Task<DateValueStampBatchResult> StampDateOnlyConditionallyAsync(
        IReadOnlyList<DateValueStampCandidate> candidates,
        CancellationToken ct = default
    );

    /// <summary>
    /// Loads a deterministic, capped no-tracking batch of live <see cref="CustomFieldValue"/> rows
    /// across tenants for reconciliation, optionally narrowed by <paramref name="entityTypeKey"/>
    /// and <paramref name="tenantId"/> (including platform-owned <c>null</c> tenant rows).
    /// </summary>
    Task<IReadOnlyList<Entity>> GetForReconciliationIgnoringTenantAsync(
        string? entityTypeKey,
        Guid? tenantId,
        int maxRows,
        CancellationToken ct = default
    );
}
