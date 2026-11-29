using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace CustomFields.Domain.Entities;

/// <summary>
/// One stored value for one CustomField definition on one host record. The host is
/// referenced polymorphically by its stable entity-type key plus the record's own id --
/// never a cross-module foreign key -- so CustomFields stays decoupled from every other
/// module's schema (same pattern as WorkItem). Exactly one Value* column is populated,
/// selected by the owning definition's ValueType; a cleared field is a row with all
/// Value* columns null (rows are never deleted on clear -- see
/// reports/SCRIPE_CustomFields_Platform_Capability_Design_2026-08-10.md §5.3).
/// </summary>
public class CustomFieldValue : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Owning definition. Same module and DbContext, so a real FK is legal here.</summary>
    public Guid CustomFieldId { get; set; }
    public virtual CustomField CustomFieldNavigation { get; set; } = null!;

    /// <summary>Denormalized from the definition so owner lookups are a single-table index seek.</summary>
    public string EntityTypeKey { get; set; } = null!;

    /// <summary>Id of the host record in its own module (no cross-module FK).</summary>
    public Guid OwnerEntityId { get; set; }

    [AuditRedacted]
    public string? ValueText { get; set; } // Text, Select

    [AuditRedacted]
    public decimal? ValueNumber { get; set; } // Number
    public bool? ValueBoolean { get; set; } // Boolean

    [AuditRedacted]
    public DateTime? ValueDate { get; set; } // Date (residue) and DateTime, stored UTC

    /// <summary>Wave 3.1 Task 3 (ruling R6/R7). Both tables get these three columns, not just
    /// EntityFieldValue's -- the read cutover is off in every environment
    /// (CustomFields:Cutover:Enabled is absent from all appsettings files), so this table
    /// remains the live read source everywhere. See EntityFieldValue's own doc comments on
    /// these same three columns for the full reasoning.</summary>
    [AuditRedacted]
    public DateOnly? ValueDateOnly { get; set; } // Date (true calendar date)
    public string? ValueTimeZoneId { get; set; } // DateTime's IANA zone id, per value

    [AuditRedacted]
    public string? ValueLongText { get; set; } // LongText, unbounded (CLOB on Oracle)

    /// <summary>Wave 3.3 Backend Task A (ruling R2). Same reasoning as EntityFieldValue's own
    /// doc comment on this column: both tables get it, because the read cutover is off in every
    /// environment, so this table remains the live read source everywhere.</summary>
    public string? ValueCurrencyCode { get; set; } // Currency's ISO 4217 alpha-3 code, per value

    /// <summary>Wave 4. Same reasoning as EntityFieldValue's own doc comments on these two columns:
    /// both tables get the pair, because the read cutover is off in every environment, so this table
    /// remains the live read source everywhere. ValueTargetEntityTypeKey is the TARGET record's
    /// entity type, NOT the owner's -- EntityTypeKey above is the owner's.</summary>
    public string? ValueTargetEntityTypeKey { get; set; } // EntityReference/UserReference target type
    public Guid? ValueTargetEntityId { get; set; } // EntityReference/UserReference target id
}
