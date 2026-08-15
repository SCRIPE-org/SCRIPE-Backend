using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace CustomFields.Domain.Entities;

/// <summary>
/// Typed value linked by stable entity reference (SCRIPE_Ultimate_Master_Blueprint.md
/// Appendix A.12's EntityFieldValue contract), the eventual replacement for
/// CustomFieldValue. Same storage shape as CustomFieldValue (four typed
/// columns, one populated per row, cleared-not-deleted on clear) plus two
/// additions: FieldVersionId (so a historical value stays interpretable
/// against the exact schema it was captured under, per the design spec's
/// domain invariant "Published field versions remain interpretable for
/// historical values") and ValueOptionId (design spec §1 decision D5: a
/// Select value stores the FieldOption's id, not its display label). This
/// wave (design spec §8, Step 1.1 Expand) creates this table only --
/// nothing reads or writes it yet; CustomFieldValue remains the live
/// values table until a later wave's Backfill/Dual-write/Cutover/Contract
/// steps retire it.
/// </summary>
public class EntityFieldValue : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Denormalized from the definition, same "single-table index seek" reasoning as CustomFieldValue.EntityTypeKey.</summary>
    public string EntityTypeKey { get; set; } = null!;

    /// <summary>Id of the host record in its own module. No cross-module FK -- same convention as CustomFieldValue.OwnerEntityId.</summary>
    public Guid OwnerEntityId { get; set; }

    /// <summary>Same module and DbContext, so a real FK is legal here.</summary>
    public Guid FieldDefinitionId { get; set; }
    public FieldDefinition FieldDefinitionNavigation { get; set; } = null!;

    /// <summary>Which schema version this value was captured under. Same module and DbContext, so a real FK is legal here.</summary>
    public Guid FieldVersionId { get; set; }
    public FieldVersion FieldVersionNavigation { get; set; } = null!;

    /// <summary>Exactly one Value* column is populated per row, chosen by FieldVersion.ValueType -- same convention as CustomFieldValue.</summary>
    public string? ValueText { get; set; }
    public decimal? ValueNumber { get; set; }
    public bool? ValueBoolean { get; set; }
    public DateTime? ValueDate { get; set; }

    /// <summary>Populated for a Select value instead of ValueText, per design spec §1 decision D5. Same module and DbContext, so a real FK is legal here.</summary>
    public Guid? ValueOptionId { get; set; }
    public FieldOption? ValueOptionNavigation { get; set; }

    /// <summary>App-managed optimistic concurrency token -- see this plan's Global Constraints for why this is a Guid, not a byte[] RowVersion.</summary>
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();
}
