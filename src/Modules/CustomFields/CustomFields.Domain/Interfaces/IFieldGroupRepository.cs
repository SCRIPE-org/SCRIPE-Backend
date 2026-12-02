using Core.Domain.Abstractions;
using CustomFields.Domain.Entities;

namespace CustomFields.Domain.Interfaces;

/// <summary>
/// FieldGroup repository interface (Wave 5 row 5.2). FieldGroup shipped as an inert
/// stub in Wave 1.1 -- this is its first read/write path.
/// </summary>
public interface IFieldGroupRepository : IRepository<FieldGroup, Guid>
{
    /// <summary>
    /// Every non-deleted group for one entity type, ordered by SortOrder then LabelEn --
    /// the order a Field Groups & Layout admin screen renders them in. The tenant global
    /// query filter (applied to every ITenantAwareEntity, see CustomFieldsDbContext)
    /// already admits both the caller's own tenant rows and platform-global
    /// (TenantId == null) rows, same inheritance convention as CustomField.
    /// </summary>
    Task<IReadOnlyList<FieldGroup>> GetByEntityTypeAsync(
        string entityTypeKey,
        CancellationToken ct = default
    );

    /// <summary>
    /// Whether a group with this stable key already exists for the same entity type (Wave 6 row 6.5).
    ///
    /// <para>
    /// <b>The real enforcement, not a convenience check.</b> The unique index on
    /// <c>(TenantId, EntityTypeKey, StableKey)</c> cannot protect platform-global rows: <c>TenantId</c>
    /// is nullable, so the index is auto-filtered to non-null on SqlServer and Oracle and NULL-distinct
    /// on PostgreSql. Two platform groups could therefore share a key on every provider without the
    /// database objecting.
    /// </para>
    ///
    /// <para>
    /// Soft-deleted rows are deliberately INCLUDED, exactly as
    /// <c>ICustomFieldRepository.KeyExistsAsync</c> documents: the index has no filter, so it still
    /// counts them, and excluding them here would let this check pass and then have SaveChanges throw.
    /// The key frees up when the cleanup job purges the row, not when it is soft-deleted.
    /// </para>
    /// </summary>
    Task<bool> StableKeyExistsAsync(
        string entityTypeKey,
        string stableKey,
        Guid? excludeId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Every group for one entity type INCLUDING soft-deleted ones, with the tenant filter applied
    /// (Wave 6 row 6.5's backfill and import both need to see keys that are occupied but hidden).
    /// </summary>
    Task<IReadOnlyList<FieldGroup>> GetByEntityTypeIncludingDeletedAsync(
        string entityTypeKey,
        CancellationToken ct = default
    );

    /// <summary>
    /// Every group across every entity type and every tenant, including soft-deleted ones. Used only
    /// by the one-shot stable-key backfill, which is a platform-wide sweep by definition.
    /// </summary>
    Task<IReadOnlyList<FieldGroup>> GetAllIgnoringTenantIncludingDeletedAsync(
        CancellationToken ct = default
    );
}
