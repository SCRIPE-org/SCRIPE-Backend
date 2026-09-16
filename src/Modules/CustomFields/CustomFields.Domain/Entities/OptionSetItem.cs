using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using CustomFields.Domain.Enums;

namespace CustomFields.Domain.Entities;

/// <summary>
/// One entry in an <see cref="OptionSetVersion"/>'s list. The source that a bound
/// <see cref="FieldVersion"/>'s <see cref="FieldOption"/> rows are materialised FROM.
///
/// <para>
/// <b>Why this is not simply reused as the option itself.</b>
/// <c>EntityFieldValue.ValueOptionId</c> and <c>EntityFieldValueOption.FieldOptionId</c> both point
/// at <see cref="FieldOption"/>, and that is the busiest table in the module. Repointing those
/// columns here would mean migrating the hottest data in CustomFields across three providers with a
/// live dual-write. Materialising instead -- copying items into the bound version's own FieldOption
/// rows and tagging each with <c>FieldOption.OptionSetItemId</c> -- leaves the value tables and
/// every existing read path completely untouched. The duplication is far cheaper than that
/// migration.
/// </para>
///
/// <para>
/// <b>Materialisation is COPIED per bound FieldVersion, never shared.</b> Each binding field gets its
/// own FieldOption rows, stamped with that field's tenant. Sharing one row set across tenants was
/// considered and rejected as unsafe: FieldOption's unique index is <c>(FieldVersionId, Key)</c> with
/// no tenant component, its repository reads with the tenant filter off, and the base repository
/// updates by primary key with no tenant re-check -- so a shared row set would put a cross-tenant
/// write within reach. The cost of copying is row count; the cost of sharing is a tenant-isolation
/// breach.
/// </para>
///
/// <para>
/// Reuses <see cref="FieldOptionStatus"/> rather than adding a parallel three-state enum.
/// </para>
/// </summary>
public class OptionSetItem : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>Denormalized from the parent OptionSetVersion, same reasoning as FieldOption.TenantId.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Same module and DbContext, so a real FK is legal here.</summary>
    public Guid OptionSetVersionId { get; set; }
    public virtual OptionSetVersion OptionSetVersionNavigation { get; set; } = null!;

    /// <summary>
    /// Machine key, immutable, unique per OptionSetVersionId.
    ///
    /// <para>
    /// A materialised <see cref="FieldOption"/> derives its own <c>Key</c> from this value rather
    /// than from a positional counter, so the identity of the set survives a rebind. Positional keys
    /// ("opt-1", "opt-2") would collide with hand-authored options on the same version -- which is a
    /// supported combination -- and would let a rebind relabel a row in place while
    /// <c>ValueOptionId</c> kept resolving, silently changing what a stored value means.
    /// </para>
    /// </summary>
    public string Key { get; set; } = null!;

    public string LabelEn { get; set; } = null!;
    public string? LabelAr { get; set; }

    /// <summary>Palette token. Decorative only -- option colour is never meaning (WCAG 1.4.1).</summary>
    public string? Color { get; set; }

    /// <summary>Icon reference. This is how flags work for a country set.</summary>
    public string? IconKey { get; set; }

    public int SortOrder { get; set; }

    /// <summary>See FieldOptionStatus for the three-state lifecycle.</summary>
    public FieldOptionStatus Status { get; set; } = FieldOptionStatus.Active;

    /// <summary>App-managed optimistic concurrency token -- see OptionSet.ConcurrencyStamp.</summary>
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();
}
