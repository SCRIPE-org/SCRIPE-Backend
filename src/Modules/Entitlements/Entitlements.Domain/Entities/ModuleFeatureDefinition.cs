using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Centralized registry of all features that modules expose for user plan building.
/// Modules register their features at startup via IModuleFeatureSeeder.
///
/// Only modules can register "Enforceable" features (checked by MediatR pipeline).
/// Tenant admins can also create "Label-only" features (e.g., "24/7 Support")
/// that appear in plan comparison but aren't enforced by code.
/// </summary>
public class ModuleFeatureDefinition : AuditableEntity<Guid>
{
    /// <summary>Unique feature key (e.g., "erp.max_invoices_per_month").</summary>
    [MaxLength(200)]
    public string Key { get; set; } = string.Empty;

    /// <summary>Module that owns this feature (e.g., "ERP", "HR", "Chat").</summary>
    [MaxLength(100)]
    public string Module { get; set; } = string.Empty;

    /// <summary>English display name.</summary>
    [MaxLength(300)]
    public string DisplayNameEn { get; set; } = string.Empty;

    /// <summary>Arabic display name.</summary>
    [MaxLength(300)]
    public string DisplayNameAr { get; set; } = string.Empty;

    /// <summary>English description.</summary>
    [MaxLength(1000)]
    public string? DescriptionEn { get; set; }

    /// <summary>Arabic description.</summary>
    [MaxLength(1000)]
    public string? DescriptionAr { get; set; }

    /// <summary>How the value should be interpreted.</summary>
    public FeatureValueType Type { get; set; }

    /// <summary>Default value when not explicitly set in a plan.</summary>
    [MaxLength(500)]
    public string DefaultValue { get; set; } = string.Empty;

    /// <summary>
    /// If true, MediatR pipeline enforces this feature at runtime.
    /// Only code-registered features can be enforceable.
    /// Label-only features (e.g., "Priority Support") are NOT enforceable.
    /// </summary>
    public bool IsEnforceable { get; set; }

    /// <summary>Unit of measurement for display (e.g., "invoices", "GB", "users").</summary>
    [MaxLength(50)]
    public string? Unit { get; set; }

    /// <summary>Display sort order within the module.</summary>
    public int SortOrder { get; set; }

    /// <summary>Whether this feature was registered by code (vs. manually created by tenant admin).</summary>
    public bool IsSystemDefined { get; set; }
}
