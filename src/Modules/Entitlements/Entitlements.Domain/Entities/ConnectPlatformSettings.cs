using System.ComponentModel.DataAnnotations.Schema;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Singleton — exactly ONE row, always.
/// Stores runtime-configurable platform-wide Stripe Connect settings.
/// Use ConnectPlatformSettings.SingletonId to reference it.
///
/// Resolution chain for commission rates:
///   TenantStripeAccount.CommissionRate (tenant override)
///   → ConnectPlatformSettings.GlobalCommissionRate (platform default)
///   → StripeSettings.DefaultCommissionRate (appsettings fallback)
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
}
