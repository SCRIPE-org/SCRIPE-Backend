using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using CustomFields.Domain.Enums;

namespace CustomFields.Domain.Entities;

/// <summary>
/// One option in a Select/MultiSelect FieldVersion's option list, replacing
/// the current flat newline-delimited CustomField.Options string (design
/// spec §1 decision D5: "Options are {id, labelEn, labelAr, color, order,
/// status} and values store the option id" -- the single clearest
/// anti-pattern the design survey found: storing by label, not id, is the
/// one thing that breaks rename-without-data-loss).
///
/// STATUS (corrected 2026-08-20): this table is LIVE and load-bearing. The
/// original comment here said "nothing reads or writes it yet" and that
/// CustomField.Options remained the live storage -- true when the Expand
/// migration shipped, stale ever since the Backfill step ran.
/// SaveEntityCustomFieldValuesCommandHandler resolves
/// EntityFieldValue.ValueOptionId against these rows and maintains
/// EntityFieldValueOption child rows keyed (EntityFieldValueId,
/// FieldOptionId). Treat this as the authoritative option storage.
/// </summary>
public class FieldOption : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>Denormalized from the parent FieldVersion, same reasoning as FieldVersion.TenantId.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Same module and DbContext, so a real FK is legal here.</summary>
    public Guid FieldVersionId { get; set; }
    public FieldVersion FieldVersionNavigation { get; set; } = null!;

    /// <summary>Machine key, immutable, unique per FieldVersionId. What EntityFieldValue.ValueOptionId actually points at.</summary>
    public string Key { get; set; } = null!;

    public string LabelEn { get; set; } = null!;
    public string? LabelAr { get; set; }

    /// <summary>Palette token. Decorative only (design spec §5.2: "Option color is decoration, never meaning" -- WCAG 1.4.1).</summary>
    public string? Color { get; set; }

    /// <summary>Icon reference -- this is how flags work for a country/currency Option Set (design spec §4.3 Tier D: countries are a Select bound to a platform option set, not a standalone value type).</summary>
    public string? IconKey { get; set; }

    public int SortOrder { get; set; }

    /// <summary>See FieldOptionStatus's doc comment for the three-state lifecycle.</summary>
    public FieldOptionStatus Status { get; set; } = FieldOptionStatus.Active;

    /// <summary>App-managed optimistic concurrency token -- see this plan's Global Constraints for why this is a Guid, not a byte[] RowVersion.</summary>
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();
}
