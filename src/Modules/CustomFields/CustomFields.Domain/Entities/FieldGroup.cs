using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace CustomFields.Domain.Entities;

/// <summary>
/// Ordered UI grouping of field definitions for one entity type -- e.g. a
/// "Contact Details" group and a "Compliance" group on the same Person form.
/// Purely a display/ordering concern: grouping a field is optional
/// (FieldDefinition.FieldGroupId is nullable) and has no effect on
/// validation, storage, or the values API. This wave (design spec §8, Step
/// 1.1 Expand) creates this table and the optional FK from FieldDefinition
/// so a later wave (the Field Groups & Layout admin page, design spec §7)
/// doesn't need its own migration -- nothing reads or writes FieldGroup rows
/// yet.
/// </summary>
public class FieldGroup : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>Null = platform/global group inherited by every tenant, same convention as CustomField.TenantId.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Which entity type this group applies to, e.g. "party.person". Same registry as CustomField.EntityTypeKey.</summary>
    public string EntityTypeKey { get; set; } = null!;

    public string LabelEn { get; set; } = null!;
    public string? LabelAr { get; set; }

    public int SortOrder { get; set; }

    /// <summary>
    /// App-managed optimistic concurrency token, regenerated on every write
    /// by whichever later-wave command handler mutates this row. Guid, not
    /// [Timestamp]/byte[] -- see this plan's Global Constraints for why.
    /// </summary>
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();
}
