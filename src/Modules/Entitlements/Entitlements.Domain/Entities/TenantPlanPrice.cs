// FENCE: Future Catalog.CustomerPlanPrice — do NOT add new features. Migrate when Catalog (Phase 7) is ready.
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Entitlements.Domain.Entities;

/// <summary>
/// A single price point for a tenant plan — supports multi-currency × multi-cycle pricing.
/// Mirrors <see cref="EditionPrice"/> from Tier 1.
///
/// Examples:
///   - USD / Monthly / 9.99
///   - EUR / Monthly / 8.99
///   - USD / Yearly / 99.99
///   - USD / Lifetime / 299.99
///
/// Managed inline with the plan (no independent soft-delete lifecycle).
/// </summary>
public class TenantPlanPrice : AuditableEntity<Guid>
{
    /// <summary>The plan this price belongs to.</summary>
    public Guid TenantPlanId { get; set; }

    /// <summary>ISO 4217 currency code, stored uppercase (e.g. "USD", "EUR").</summary>
    [Required]
    [MaxLength(10)]
    public string Currency { get; set; } = "USD";

    /// <summary>Billing cycle for this price point.</summary>
    public PlanBillingCycle BillingCycle { get; set; }

    /// <summary>
    /// Price amount for this currency/cycle combination.
    /// 0 = free tier at this cycle.
    /// </summary>
    [Column(TypeName = "decimal(18,2)")]
    [Range(0, 999_999_999)]
    public decimal Amount { get; set; }

    // ── Navigation ──
    public virtual TenantPlan TenantPlan { get; set; } = null!;
}
