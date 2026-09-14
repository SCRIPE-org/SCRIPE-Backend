using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace CustomFields.Domain.Entities;

/// <summary>
/// One selected option for a MultiSelect EntityFieldValue (design spec §4.3 Tier A;
/// user decision PD-3: child option table, not a separate MultiSelect table; Wave 3.1
/// ruling R1). The parent EntityFieldValue row stays exactly one row per (owner,
/// definition) -- ruling R2 keeps EntityFieldValueConfiguration's composite unique index
/// unchanged -- and multiplicity is carried entirely by rows in this table. No FK to
/// FieldVersion or FieldDefinition (ruling R3): a third FK would re-create the SQL Server
/// error-1785 cascade convergence that this table's two delete behaviours were chosen to
/// avoid (see EntityFieldValueOptionConfiguration for the full trace). This wave (Wave 3.1
/// Task 3) creates this table only -- nothing reads or writes it yet; Task 8 wires
/// MultiSelect's write path and Task 9 extends reconciliation to cover it.
/// </summary>
public class EntityFieldValueOption : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>Mirrors the parent EntityFieldValue's TenantId exactly, written from the
    /// parent, never independently. Required to exist: BaseDbContext.ApplyTenantFilters finds
    /// its filter target by reflection on a property literally named "TenantId" of type
    /// Guid/Guid?, so an entity without it gets no tenant filter at all -- a silent
    /// cross-tenant read, not a loud one. And it must mirror the parent exactly, or a child
    /// row can be invisible while its parent is visible (silently dropping a selected option)
    /// or vice versa.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Same module and DbContext, so a real FK is legal here. This is the one
    /// cascading path allowed to converge on this table (see the configuration's OnDelete
    /// comment): deleting the parent value purges its child rows, and deleting a
    /// FieldDefinition still transitively purges both via the existing
    /// FieldVersion -> EntityFieldValue cascade.</summary>
    public Guid EntityFieldValueId { get; set; }
    public virtual EntityFieldValue EntityFieldValueNavigation { get; set; } = null!;

    /// <summary>What EntityFieldValue.ValueOptionId points at for Select; here, one row per
    /// selected option for MultiSelect. NoAction, not Cascade -- FieldOption is already
    /// reachable from FieldVersion by its own cascading path, so a second cascading path here
    /// would converge two cascade paths on this table from the same FieldVersion ancestor
    /// (SQL Server error 1785). See the configuration for the full reasoning.</summary>
    public Guid FieldOptionId { get; set; }
    public virtual FieldOption FieldOptionNavigation { get; set; } = null!;

    /// <summary>The order the user selected in -- information that cannot be recovered later.
    /// Display uses the admin-authored FieldOption.SortOrder instead, so a table column stays
    /// scannable and a value looks the same on every record: store more, display stable.</summary>
    public int SortOrder { get; set; }

    /// <summary>D12's text fallback, required rather than decorative. FieldOption.Key is a
    /// positional id ("opt-{i+1}" by definition-list order, not label-derived), and
    /// UpdateCustomFieldCommandHandler mutates LabelEn in place while preserving Id on an
    /// admin reorder -- so a stored option id's meaning can silently change over time. Select
    /// survives this only because both its write paths also store the label text (D12); a
    /// child table holding only ids would have no equivalent fallback. Populated from
    /// FieldOption.LabelEn at write time.</summary>
    public string OptionLabelSnapshot { get; set; } = null!;
}
