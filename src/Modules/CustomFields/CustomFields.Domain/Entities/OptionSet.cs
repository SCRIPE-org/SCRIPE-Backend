using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace CustomFields.Domain.Entities;

/// <summary>
/// A reusable, named option list -- "Countries", "Age Groups" -- that many Select/MultiSelect fields
/// can share, instead of each field owning a private copy of the same twenty labels.
///
/// <para>
/// The mutable parent of an immutable version chain, exactly the shape already proven twice in this
/// codebase: <see cref="FieldDefinition"/> / <see cref="FieldVersion"/> here, and
/// <c>Entitlements.Domain.Entities.TenantPlan</c> / <c>TenantPlanVersion</c> there. Editing a set
/// creates a new <see cref="OptionSetVersion"/>; it never rewrites a published one, because a
/// published version is what stored values were captured against.
/// </para>
///
/// <para>
/// <b>Ownership is DERIVED, not stored.</b> <c>TenantId == null</c> means platform-owned and
/// inherited by every tenant, exactly as it does for <see cref="CustomField"/> and
/// <see cref="FieldGroup"/>. A separate ownership enum was considered and rejected: every existing
/// tenant guard in this module reads <c>TenantId</c>, so a second stored copy of the same fact would
/// be a source of truth those guards could silently disagree with.
/// <see cref="IsSystemManaged"/> below carries the one thing <c>TenantId</c> genuinely cannot say.
/// </para>
/// </summary>
public class OptionSet : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>Null = platform-owned, inherited by every tenant. Same convention as CustomField.TenantId.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Immutable machine key, unique per tenant -- the portable identity of the set across
    /// environments, for the same reason <see cref="FieldGroup.StableKey"/> exists: an exported
    /// schema bundle has to name a set by something that survives a move, and neither a
    /// per-environment Guid nor a mutable display label can.
    ///
    /// <para>
    /// <b>A platform-owned set (TenantId == null) gets no database uniqueness protection on any
    /// provider.</b> A unique index over a nullable column is auto-filtered to "TenantId IS NOT NULL"
    /// on SqlServer and Oracle, and treats NULLs as distinct on PostgreSql. So the application-level
    /// guard on the create path is the real enforcement for platform sets, and the index is only a
    /// backstop for tenant-owned rows -- the identical situation already documented on FieldGroup.
    /// </para>
    /// </summary>
    public string StableKey { get; set; } = null!;

    public string LabelEn { get; set; } = null!;
    public string? LabelAr { get; set; }

    /// <summary>Free text for the admin surface. Never rendered to an end user.</summary>
    public string? Description { get; set; }

    /// <summary>
    /// True for a set whose contents are maintained by the platform's own code or seed data and must
    /// not be edited through the admin API by anyone -- including a Super Admin.
    ///
    /// <para>
    /// This is the one fact <c>TenantId</c> cannot express. <c>TenantId == null</c> already means
    /// "platform-owned, inherited by all", but a platform-owned set is still normally editable by a
    /// Super Admin. An ISO 3166 country list is not: editing it would put the deployment out of sync
    /// with the code that maps those keys. Hence a flag rather than a fourth ownership state.
    /// </para>
    ///
    /// <para>
    /// Defaults to false, which is the safe default for a row a migration backfills. A set wrongly
    /// marked system-managed becomes uneditable with no way to fix it through the API; one wrongly
    /// left editable is merely as editable as every set that exists today.
    /// </para>
    /// </summary>
    public bool IsSystemManaged { get; set; }

    /// <summary>App-managed optimistic concurrency token -- a Guid, not a byte[] RowVersion, per this module's convention.</summary>
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();
}
