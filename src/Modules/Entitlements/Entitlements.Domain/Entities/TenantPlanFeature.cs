using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Maps a feature to a tenant plan with a configured value.
/// Tenant admin selects which features to include and sets their values/limits.
///
/// Example:
///   Plan "Gold" includes:
///     - erp.max_invoices_per_month = "100" (limit)
///     - erp.free_delivery = "true" (boolean)
///     - erp.export_formats = "csv,pdf,xlsx" (string)
/// </summary>
public class TenantPlanFeature : Entity<Guid>
{
    /// <summary>Parent plan.</summary>
    public Guid TenantPlanId { get; set; }

    /// <summary>Feature key (e.g., "erp.max_invoices_per_month").</summary>
    [MaxLength(200)]
    public string FeatureKey { get; set; } = string.Empty;

    /// <summary>Feature value (e.g., "100", "true", "csv,pdf").</summary>
    [MaxLength(500)]
    public string Value { get; set; } = string.Empty;

    /// <summary>
    /// Whether this feature is included in the plan.
    /// False = explicitly excluded (overrides default).
    /// </summary>
    public bool IsIncluded { get; set; } = true;

    // ── Navigation ──
    public virtual TenantPlan TenantPlan { get; set; } = null!;
}
