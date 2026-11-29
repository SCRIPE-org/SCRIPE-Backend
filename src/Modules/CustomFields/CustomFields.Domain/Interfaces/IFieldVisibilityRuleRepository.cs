using Core.Domain.Abstractions;
using CustomFields.Domain.Entities;

namespace CustomFields.Domain.Interfaces;

/// <summary>
/// FieldVisibilityRule repository (Wave 5 row 5.3). The table shipped inert in Wave 1.1; this is its
/// first read/write path.
/// </summary>
public interface IFieldVisibilityRuleRepository : IRepository<FieldVisibilityRule, Guid>
{
    /// <summary>
    /// Every non-deleted rule attached to any of the given <c>FieldVersion</c> ids, **tenant-scoped**,
    /// ordered by <c>Priority</c> then <c>Id</c>.
    ///
    /// TENANT SCOPING IS THE WHOLE POINT OF THIS METHOD (pre-plan ruling R2c)
    /// --------------------------------------------------------------------
    /// This deliberately does NOT follow <see cref="IFieldVersionRepository.GetByDefinitionIdsAsync"/>,
    /// which uses <c>AsNoTrackingIgnoreFilters()</c> and therefore discards the tenant filter. That is
    /// defensible for versions, whose callers already know which tenant's definition ids they hold. It
    /// is **not** defensible for rules: <c>FieldVisibilityRule.TenantId</c> is its own nullable,
    /// denormalized column, and a global <c>CustomField</c> has a global <c>FieldDefinition</c> and
    /// <c>FieldVersion</c>. So a rule authored by tenant A against a GLOBAL field's version, loaded
    /// filter-free, would be applied to tenant B — a cross-tenant enforcement leak in a feature whose
    /// entire job is deciding what is shown.
    ///
    /// Using the filtered helpers means the ambient
    /// <c>TenantId == null || TenantId == CurrentTenantId</c> filter applies, which is exactly the
    /// admission rule wanted: platform-global rules apply to everyone, a tenant's own rules apply to
    /// that tenant, and another tenant's rules are invisible.
    ///
    /// WHY THIS TAKES VERSION IDS RATHER THAN JOINING FROM DEFINITIONS
    /// -------------------------------------------------------------
    /// Callers already hold the version ids — the save handler bulk-loads
    /// <c>versionsByDefinitionId</c> before its per-definition loop, and read handlers resolve the same
    /// way. Passing them in keeps this a single indexed lookup against the existing
    /// <c>(FieldVersionId, Priority)</c> index rather than a three-table join whose provider
    /// translation cannot be verified in this environment (P-7).
    ///
    /// It also gets soft-delete correctness for free (ruling R2b): version ids are derived from
    /// **active, non-deleted** definitions, so a deleted or deactivated field's versions are never in
    /// the set and its rules are never loaded — without needing a join to prove it.
    /// </summary>
    Task<IReadOnlyList<FieldVisibilityRule>> GetByVersionIdsAsync(
        IReadOnlyCollection<Guid> fieldVersionIds,
        CancellationToken ct = default
    );

    /// <summary>
    /// Every non-deleted rule on ONE version, tenant-scoped. Used by the configuration surface, where
    /// the caller is administering a single field's rules.
    /// </summary>
    Task<IReadOnlyList<FieldVisibilityRule>> GetByVersionIdAsync(
        Guid fieldVersionId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Ids of every visibility rule targeting the given versions, including soft-deleted ones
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
    ///
    /// <para>
    /// This is the one descendant type that IS soft-deleted in normal operation —
    /// <c>DeleteFieldVisibilityRuleCommandHandler</c> sets the flags rather than removing the row —
    /// so without this method "who removed the rule that was hiding this field?" has no answer.
    /// </para>
    /// </summary>
    Task<IReadOnlyList<Guid>> GetIdsByVersionIdsIncludingDeletedAsync(
        IReadOnlyCollection<Guid> fieldVersionIds,
        CancellationToken ct = default
    );

    /// <summary>
    /// Every rule on the given versions, ACROSS ALL TENANTS, for carry-forward when a new version is
    /// minted (P-10).
    ///
    /// <para>
    /// <b>Why this exists separately from <see cref="GetByVersionIdsAsync"/>, which is
    /// tenant-filtered.</b> A rule's <c>TenantId</c> is the tenant that AUTHORED it, not the tenant
    /// that owns the field — deliberately, so that one tenant adding a rule to a platform-global field
    /// does not write a rule applying to everybody else's records. The consequence is that a
    /// platform-global field carries a separate set of rules per tenant.
    /// </para>
    ///
    /// <para>
    /// So a carry-forward reading through the tenant filter would copy only the publishing tenant's
    /// rules and silently drop every other tenant's — leaving those tenants with a new version that has
    /// no rules at all. Zero rules means nothing hidden, so the field would become unconditionally
    /// visible for all of them, inside a handler that appeared to have solved the problem. Copying must
    /// see every tenant's rules and must preserve each rule's own <c>TenantId</c> verbatim.
    /// </para>
    /// </summary>
    Task<IReadOnlyList<FieldVisibilityRule>> GetByVersionIdsIgnoringTenantAsync(
        IReadOnlyCollection<Guid> fieldVersionIds,
        CancellationToken ct = default
    );
}
