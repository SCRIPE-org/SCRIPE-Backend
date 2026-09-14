using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using CustomFields.Domain.Enums;

namespace CustomFields.Domain.Entities;

/// <summary>
/// Immutable schema/version snapshot, child of one FieldDefinition. Carries
/// everything that can change over a field's lifetime without disturbing
/// historical values captured under an earlier version: ValueType, per-type
/// config, options reference, placeholders, effective dates. Mirrors
/// SCRIPE_Ultimate_Master_Blueprint.md Appendix A.12's FieldVersion contract
/// and copies the "mutable parent + immutable versioned children, exactly
/// one Published at a time" shape already proven in this codebase by
/// Entitlements.Domain.Entities.TenantPlan / TenantPlanVersion.
///
/// STATUS (corrected 2026-08-20): this table is LIVE. The original comment
/// here said "nothing reads or writes it yet", which was true when the
/// Expand migration shipped and has been stale since. Versions are created
/// and read by the create/update handlers, the visibility-rule loader, the
/// value save path and the schema export.
/// </summary>
public class FieldVersion : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>Denormalized from the parent FieldDefinition, same "single-table index seek" reasoning as CustomFieldValue.EntityTypeKey.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Same module and DbContext as FieldDefinition, so a real FK is legal here (contrast with the no-cross-module-FK rule).</summary>
    public Guid FieldDefinitionId { get; set; }
    public FieldDefinition FieldDefinitionNavigation { get; set; } = null!;

    /// <summary>1-based, immutable once this version is Published. Unique per FieldDefinitionId.</summary>
    public int VersionNumber { get; set; }

    /// <summary>
    /// Optional binding to a shared <see cref="OptionSetVersion"/> (P-4). Null = this version owns
    /// its options outright, which is every version that exists today.
    ///
    /// <para>
    /// Bound to a VERSION rather than to an OptionSet, deliberately: a shared set is edited
    /// independently of every field using it, so a set-level reference would let a later edit
    /// retroactively change what values already stored against the old item list mean. Publishing
    /// set v2 leaves this pointing at v1 until an admin explicitly rebinds.
    /// </para>
    ///
    /// <para>
    /// A bare scalar with no navigation property, matching <see cref="FieldDefinition.FieldGroupId"/>
    /// -- the house shape for a nullable same-module FK. (Contrast
    /// <see cref="FieldDefinitionNavigation"/> above, which is a REQUIRED FK and so does carry one.)
    /// </para>
    /// </summary>
    public Guid? OptionSetVersionId { get; set; }

    /// <summary>
    /// Reuses the existing CustomFieldValueType enum unchanged -- this wave
    /// does not add new value types (that's Wave 3); it only moves the
    /// existing 5 onto the new versioned schema shape.
    /// </summary>
    public CustomFieldValueType ValueType { get; set; }

    /// <summary>
    /// Per-type configuration blob (design spec §1 decision D2: "Per-type
    /// configuration is tenant-owned and validated against a code-owned JSON
    /// Schema per type"). Unbounded text (no MaxLength) since real-world
    /// config size isn't known yet -- deliberately not typed as jsonb/CLOB
    /// to stay provider-portable as a plain string, matching every other
    /// text column in this module. Not validated against anything in this
    /// wave -- that schema-validation machinery is Wave 2.
    /// </summary>
    public string? ConfigJson { get; set; }

    public string? PlaceholderEn { get; set; }
    public string? PlaceholderAr { get; set; }

    /// <summary>See FieldVersionStatus's doc comment for the transition rule and the "only one Published" invariant.</summary>
    public FieldVersionStatus Status { get; set; } = FieldVersionStatus.Draft;

    public DateTime? EffectiveFromUtc { get; set; }
    public DateTime? EffectiveToUtc { get; set; }

    public DateTime? PublishedAtUtc { get; set; }
    public Guid? PublishedBy { get; set; }

    /// <summary>App-managed optimistic concurrency token -- see this plan's Global Constraints for why this is a Guid, not a byte[] RowVersion.</summary>
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();

    /// <summary>See FieldDefinition.CorrelationId's doc comment.</summary>
    public string? CorrelationId { get; set; }
}
