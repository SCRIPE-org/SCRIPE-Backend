using System.ComponentModel.DataAnnotations;

namespace Compliance.Domain.Entities;

/// <summary>
/// Registry of PII fields across all modules.
/// Provides a centralized data inventory for compliance officers.
/// Seeded by each module's provider and kept current by the DataInventoryJob.
/// Items can be platform-seeded or tenant-specific (if TenantId is provided).
/// </summary>
public class DataInventoryItem : AuditableEntity<Guid>
{
    /// <summary>Optional tenant identifier for tenant-specific processing activities.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Module that owns this field (e.g., "Identity", "Entitlements").</summary>
    [Required, MaxLength(100)]
    public string ModuleName { get; set; } = null!;

    /// <summary>Entity name (e.g., "Admin", "User", "Invoice").</summary>
    [Required, MaxLength(200)]
    public string EntityName { get; set; } = null!;

    /// <summary>Field name (e.g., "Email", "PhoneNumber", "IpAddress").</summary>
    [Required, MaxLength(200)]
    public string FieldName { get; set; } = null!;

    /// <summary>Human-readable description of what this field stores.</summary>
    [MaxLength(1000)]
    public string? Description { get; set; }

    /// <summary>Optional notes regarding compliance or specific processing context.</summary>
    [MaxLength(2000)]
    public string? Note { get; set; }

    /// <summary>Data category: "Contact", "Profile", "Financial", "Security", "Organisation", "Content".</summary>
    [MaxLength(100)]
    public string DataCategory { get; set; } = "Profile";

    /// <summary>Whether this field is anonymized during erasure.</summary>
    public bool IsAnonymizedOnErasure { get; set; } = true;

    /// <summary>Whether this field is included in data export.</summary>
    public bool IsIncludedInExport { get; set; } = true;

    /// <summary>Legal basis for storing this field: "Consent", "Contract", "LegalObligation", "VitalInterests", "PublicTask", "LegitimateInterests".</summary>
    [MaxLength(100)]
    public string LegalBasis { get; set; } = "Contract";

    public new bool IsActive { get; set; } = true;
}
