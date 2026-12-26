using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace CustomFields.Domain.Entities;

/// <summary>
/// Ordered UI grouping of field definitions for one entity type -- e.g. a
/// "Contact Details" group and a "Compliance" group on the same Person form.
/// Purely a display/ordering concern: grouping a field is optional
/// (FieldDefinition.FieldGroupId is nullable) and has no effect on
/// validation, storage, or the values API. The table and the optional FK
/// from FieldDefinition were created in Wave 1.1 (design spec §8, Step 1.1
/// Expand) precisely so Wave 5 row 5.2 (Field Groups & Layout, design spec
/// §7) would need no migration of its own -- and it did not: this entity now
/// has its first read/write path (CreateFieldGroupCommandHandler,
/// UpdateFieldGroupCommandHandler, DeleteFieldGroupCommandHandler,
/// ReorderFieldGroupsCommandHandler, GetFieldGroupsQueryHandler, and
/// FieldGroupsController). FieldDefinition.FieldGroupId is written from
/// CreateCustomFieldCommandHandler and UpdateCustomFieldCommandHandler.
/// </summary>
public class FieldGroup : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>Null = platform/global group inherited by every tenant, same convention as CustomField.TenantId.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Which entity type this group applies to, e.g. "contacts.person". Same registry as CustomField.EntityTypeKey.</summary>
    public string EntityTypeKey { get; set; } = null!;

    /// <summary>
    /// Immutable machine key, unique per (tenant, entity type) — the group's PORTABLE identity
    /// (Wave 6 row 6.5).
    ///
    /// <para>
    /// <b>Why this had to be added before a schema export could exist.</b> This table shipped with no
    /// unique index of any kind, so a group was identifiable only by its <c>Id</c> — a per-environment
    /// Guid — or by its display label, which is mutable and not unique. Wave 5 row 5.2 then made
    /// <c>FieldGroupId</c> part of a definition, so an exported definition now has to carry a group
    /// reference, and neither of those two candidates can survive a move between environments.
    /// </para>
    ///
    /// <para>
    /// <b>Not <c>CorrelationId</c>, which looks like the natural key and is not one.</b> That column is
    /// a request-trace id sharing <c>AuditService</c>'s source and is non-unique by construction.
    /// </para>
    ///
    /// <para>
    /// Named <c>StableKey</c> rather than <c>Key</c> to match its tier: <c>FieldDefinition.StableKey</c>
    /// is the top-level machine key in this module, while <c>Key</c> is the child-tier name
    /// (<c>FieldOption.Key</c>, unique within one <c>FieldVersionId</c>). It also makes an export
    /// self-symmetric — <c>{ entityTypeKey, stableKey, group: { stableKey } }</c>.
    /// </para>
    ///
    /// <para>
    /// IMMUTABLE after create, deliberately: a re-import matches on this value, so allowing a rename
    /// would silently turn an update into a create against a previously exported bundle. It is absent
    /// from <c>UpdateFieldGroupRequest</c> for the same reason <c>EntityTypeKey</c> is.
    /// </para>
    /// </summary>
    public string StableKey { get; set; } = null!;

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
