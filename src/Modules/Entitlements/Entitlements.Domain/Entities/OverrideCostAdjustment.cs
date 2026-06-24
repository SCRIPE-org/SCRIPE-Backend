using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Optional cost adjustment for a tenant feature override.
/// 1:1 relationship with TenantFeatureOverride — NOT every override needs a cost.
///
/// Amount is always stored in USD (base currency) for consistency.
/// When billing, the amount is converted to the tenant's subscription currency.
///
/// Examples:
///   +200.00 USD → "500 admins upgrade (deal #1234)"
///   -100.00 USD → "Volume discount for loyal customer"
///    +50.00 USD → "Extra 10GB storage"
///
/// The sign indicates direction:
///   Positive = increases subscription cost (upcharge)
///   Negative = decreases subscription cost (discount)
/// </summary>
public class OverrideCostAdjustment : AuditableEntity<Guid>
{
    /// <summary>FK → TenantFeatureOverride (1:1). The override this cost applies to.</summary>
    public Guid OverrideId { get; set; }

    /// <summary>
    /// Cost adjustment in USD (base currency).
    /// Positive = upcharge, Negative = discount.
    /// Converted to subscription currency at billing time.
    /// </summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal AmountUsd { get; set; }

    /// <summary>Sales/business justification for this cost adjustment.</summary>
    [MaxLength(500)]
    public string? Reason { get; set; }

    // ── Navigation ──
    public virtual TenantFeatureOverride Override { get; set; } = null!;
}
