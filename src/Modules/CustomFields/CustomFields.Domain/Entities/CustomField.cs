using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using CustomFields.Domain.Enums;

namespace CustomFields.Domain.Entities;

/// <summary>
/// A tenant-configurable custom field definition. Tenant-scoped when `TenantId`
/// is set; `TenantId == null` is a deliberate GLOBAL/system row (created by a
/// platform principal with no tenant context) inherited by every tenant. Attached
/// to a host entity by its stable entity-type key (from the cross-module
/// Entity-Type Registry, 2A-08) rather than an FK, so CustomFields never couples
/// to another module's schema. Values are stored per-instance and typed (no
/// MetadataJson).
/// </summary>
public class CustomField : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Stable entity-type key this field extends, e.g. "party.person" (validated against IEntityTypeRegistry).</summary>
    public string EntityTypeKey { get; set; } = null!;

    /// <summary>Machine key, unique per (tenant, entity type), e.g. "shirt_size".</summary>
    public string Key { get; set; } = null!;

    public string LabelEn { get; set; } = null!;
    public string? LabelAr { get; set; }

    /// <summary>Placeholder text shown inside the empty input on every form this
    /// field renders on (Text/Number/Select fields only — Boolean/Date inputs
    /// have no placeholder concept). Optional; a field with none renders with
    /// no placeholder, same as before this existed.</summary>
    public string? PlaceholderEn { get; set; }
    public string? PlaceholderAr { get; set; }

    public CustomFieldValueType ValueType { get; set; }
    public bool IsRequired { get; set; }

    /// <summary>Allowed options for Select fields, stored as a newline-separated list (null otherwise).</summary>
    public string? Options { get; set; }

    public int SortOrder { get; set; }
    // IsActive is inherited from Entity<Guid> (defaults to true); do not redeclare (would shadow the base).
}
