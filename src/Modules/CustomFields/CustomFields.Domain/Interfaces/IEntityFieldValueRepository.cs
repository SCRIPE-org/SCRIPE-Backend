using Core.Domain.Abstractions;
using CustomFields.Domain.Entities;

namespace CustomFields.Domain.Interfaces;

using Entity = Entities.EntityFieldValue;

/// <summary>
/// EntityFieldValue repository interface (Wave 1 Step 1.3, design spec Â§8).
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
        CancellationToken ct = default
    );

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
    /// Every EntityFieldValue.Id currently in the table, across ALL tenants
    /// (IgnoreQueryFilters -- a deliberate cross-tenant sweep, same
    /// reasoning as IFieldDefinitionRepository.GetAllIdsIgnoringTenantAsync
    /// from Step 1.2). Used as the historical value-backfill's sole
    /// idempotency check (Task 6) -- EntityFieldValue.Id is the source
    /// CustomFieldValue.Id reused verbatim, so a re-run skips any source
    /// row whose id already appears here.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetAllIdsIgnoringTenantAsync(CancellationToken ct = default);

    /// <summary>
    /// One page of every value for a field definition, across all tenants, TRACKED so the caller can
    /// convert them in place (Wave 6 row 6.2).
    ///
    /// <para>
    /// Tracked, not <c>AsNoTracking</c>, and that is the point: the type-change job mutates these rows.
    /// Cross-tenant because a platform-owned field is inherited by every tenant, so a job scoped to the
    /// caller's own tenant would convert a fraction of the data and leave the rest declaring a type it
    /// no longer stores.
    /// </para>
    ///
    /// <para>
    /// Ordered by <c>Id</c> so paging is stable. Without a deterministic order, page two of a table
    /// being written to can repeat or skip rows, and a conversion job that skips rows produces exactly
    /// the mixed state it exists to avoid.
    /// </para>
    /// </summary>
    Task<IReadOnlyList<Entity>> GetPageByDefinitionIgnoringTenantAsync(
        Guid fieldDefinitionId,
        int skip,
        int take,
        CancellationToken ct = default
    );

    /// <summary>
    /// How many values exist for a definition across all tenants. Read once before the job starts, so
    /// the paging loop has a known end and can report progress honestly.
    /// </summary>
    Task<int> CountByDefinitionIgnoringTenantAsync(
        Guid fieldDefinitionId,
        CancellationToken ct = default
    );

    /// <summary>
    /// One value row by id, across all tenants, TRACKED so the caller can write to it.
    ///
    /// <para>
    /// THE ROLLBACK COUNTERPART TO <see cref="GetPageByDefinitionIgnoringTenantAsync"/>, AND IT MUST
    /// STAY SYMMETRIC WITH IT. The forward conversion reads cross-tenant precisely because a
    /// platform-owned field (<c>TenantId == null</c>) is inherited by every tenant, so its values
    /// live under many tenant ids. A rollback that reads those same rows through the ambient tenant
    /// filter matches NOTHING for exactly the fields the forward job touched most broadly, restores
    /// nothing, counts every snapshot as "value gone" -- and the declared type gets reverted anyway,
    /// leaving the field claiming one type while its data sits in another column. That is the
    /// unreachable-data state <c>ChangeFieldTypeCommandHandler</c>'s own header calls worse than
    /// either converting or refusing.
    /// </para>
    ///
    /// <para>
    /// Do NOT substitute the base <c>FindAsync</c> here. It is
    /// <c>DbSet.Where(!IsDeleted).Where(predicate)</c> with no <c>IgnoreQueryFilters</c>, so the
    /// tenant filter still applies -- which is how this defect was introduced under a comment that
    /// claimed the read was already cross-tenant.
    /// </para>
    /// </summary>
    Task<Entity?> GetByIdIgnoringTenantAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// How many values one definition holds, broken down by the owner entity type they hang off
    /// (Wave 6 row 6.3). Tenant-scoped by the DbContext global filter.
    ///
    /// <para>
    /// Soft-deleted value rows are EXCLUDED. A deleted value is not "in use" — counting it would
    /// make the deletion gate refuse a delete that would destroy nothing.
    /// </para>
    /// </summary>
    Task<IReadOnlyList<FieldUsageByEntityType>> CountByEntityTypeForDefinitionAsync(
        Guid fieldDefinitionId,
        CancellationToken ct = default
    );

    /// <summary>
    /// The same breakdown across EVERY tenant (Wave 6 row 6.3).
    ///
    /// <para>
    /// <b>Only correct to call for a platform-owned definition</b> — one whose own
    /// <c>TenantId</c> is null. Such a definition is inherited by every tenant, so its VALUES belong
    /// to tenants while the definition belongs to nobody: a tenant-scoped count returns roughly zero
    /// while thousands of rows exist. Without this, the deletion gate would wave through the single
    /// most destructive delete the product offers.
    /// </para>
    ///
    /// <para>
    /// Deliberately a separate method rather than a <c>bool ignoreTenantFilter</c> parameter on the
    /// one above. A boolean can be passed a variable; a distinctly-named method cannot, so every
    /// cross-tenant call site is greppable.
    /// </para>
    /// </summary>
    Task<IReadOnlyList<FieldUsageByEntityType>> CountByEntityTypeForDefinitionIgnoringTenantAsync(
        Guid fieldDefinitionId,
        CancellationToken ct = default
    );

    /// <summary>
    /// How many distinct tenants hold a value for one definition, across every tenant
    /// (Wave 6 row 6.3).
    ///
    /// <para>
    /// A COUNT, never the tenant ids. An impact decision needs to know the blast radius; naming the
    /// tenants would be a cross-tenant disclosure that no caller of this needs. Counting
    /// cross-tenant and displaying cross-tenant are separate decisions, and only the first is taken
    /// here.
    /// </para>
    /// </summary>
    Task<int> CountDistinctTenantsForDefinitionIgnoringTenantAsync(
        Guid fieldDefinitionId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Loads one tracked cross-tenant batch of unmigrated Date <see cref="EntityFieldValue"/> rows
    /// (with a non-null <c>ValueDate</c> and null <c>ValueDateOnly</c>), excluding <paramref name="excludedIds"/>.
    /// </summary>
    Task<IReadOnlyList<Entity>> GetDateValueBatchForMigrationIgnoringTenantAsync(
        IReadOnlyCollection<Guid> dateVersionIds,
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
    /// Loads a deterministic, capped no-tracking batch of live <see cref="EntityFieldValue"/> rows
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

/// <summary>
/// Value count for one definition within one owner entity type (Wave 6 row 6.3).
/// </summary>
/// <param name="EntityTypeKey">The owner entity type, e.g. "staff".</param>
/// <param name="Count">Live (not soft-deleted) value rows.</param>
/// <summary>
/// Represents the FieldUsageByEntityType type.
/// </summary>
public sealed record FieldUsageByEntityType(string EntityTypeKey, int Count);
