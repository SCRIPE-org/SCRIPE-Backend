using System.ComponentModel.DataAnnotations.Schema;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Singleton — exactly ONE row, always.
/// Stores runtime-configurable platform-wide commission and payout settings.
/// Use ConnectPlatformSettings.SingletonId to reference it.
///
/// Commission rate resolution chain (single source of truth):
///   TenantStripeAccount.CommissionRate (per-tenant override, set via admin UI)
///   → Edition.ConnectCommissionRate (per-edition rate)
///   → ConnectPlatformSettings.GlobalCommissionRate (platform default, this entity)
///   → 0.10m hardcoded fallback (only if singleton row is missing)
/// </summary>
public class ConnectPlatformSettings : AuditableEntity<Guid>
{
    /// <summary>Well-known singleton ID — never changes.</summary>
    public static readonly Guid SingletonId = new("00000001-0000-0000-0000-000000000001");

    /// <summary>
    /// Platform-wide default commission rate (0.00–0.50 = 0%–50%).
    /// Applied when tenant has no per-account override.
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal GlobalCommissionRate { get; set; } = 0.10m;

    /// <summary>
    /// Default payout delay in days for newly created Connect accounts.
    /// Stripe minimum is 2 days; industry standard is 7.
    /// </summary>
    public int DefaultPayoutDelayDays { get; set; } = 7;

    /// <summary>Whether Stripe Connect is enabled platform-wide.</summary>
    public bool ConnectEnabled { get; set; } = true;

    /// <summary>
    /// Threshold amount (in USD) at which the platform auto-generates a commission invoice
    /// mid-month instead of waiting for the monthly rollup.
    /// Set to 0 to disable threshold-based invoicing (monthly-only mode).
    /// Default: 50.00 (industry standard for minimizing credit risk).
    /// </summary>
    [Column(TypeName = "decimal(10,2)")]
    public decimal CommissionInvoiceThresholdAmount { get; set; } = 50.00m;

    /// <summary>
    /// Grace period in days before an overdue commission invoice triggers tenant suspension.
    /// Default: 7 days (industry standard — gives tenant time to update payment method).
    /// </summary>
    public int CommissionInvoiceGraceDays { get; set; } = 7;
}
