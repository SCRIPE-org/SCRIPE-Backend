using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Tenant's payment collection configuration.
/// Controls how the tenant collects payments from their end-users.
///
/// Options:
/// - AdminOnly: Tenant admin manually assigns plans (no online payment)
/// - StripeConnect: End-users pay online via Stripe Checkout on connected account
/// - Hybrid: Per-plan choice (some plans free/admin, some need payment)
/// </summary>
public class TenantPaymentConfiguration : AuditableEntity<Guid>
{
    /// <summary>Tenant this configuration belongs to.</summary>
    public Guid TenantId { get; set; }

    // ── Payment Mode ──

    /// <summary>How this tenant collects payment from end-users.</summary>
    public PaymentCollectionMode Mode { get; set; } = PaymentCollectionMode.AdminOnly;

    // ── Stripe Connect ──

    /// <summary>Stripe Connected Account ID (acct_...).</summary>
    [MaxLength(100)]
    public string? StripeConnectedAccountId { get; set; }

    /// <summary>Current onboarding/verification status.</summary>
    public ConnectedAccountStatus ConnectedAccountStatus { get; set; } = ConnectedAccountStatus.None;

    /// <summary>When Stripe onboarding was completed.</summary>
    public DateTime? OnboardingCompletedAt { get; set; }

    /// <summary>Whether the connected account can accept charges.</summary>
    public bool ChargesEnabled { get; set; }

    /// <summary>Whether the connected account can receive payouts.</summary>
    public bool PayoutsEnabled { get; set; }

    // ── Commission Overrides ──

    /// <summary>Custom commission percentage (null = use platform default).</summary>
    [Column(TypeName = "decimal(5,2)")]
    public decimal? CommissionPercent { get; set; }

    /// <summary>Custom fixed commission amount in cents (null = use platform default).</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal? CommissionFixed { get; set; }

    // ── Payout Schedule ──

    /// <summary>How payouts are scheduled for this tenant.</summary>
    public PayoutSchedule PayoutSchedule { get; set; } = PayoutSchedule.Automatic;

    // ── Branding ──

    /// <summary>Statement descriptor that appears on user's bank statement.</summary>
    [MaxLength(22)] // Stripe limit
    public string? StatementDescriptor { get; set; }
}

/// <summary>How the tenant collects payments from end-users.</summary>
public enum PaymentCollectionMode
{
    /// <summary>Admin manually assigns plans. No online payment.</summary>
    AdminOnly = 0,

    /// <summary>End-users pay online via Stripe Connect.</summary>
    StripeConnect = 1,

    /// <summary>Per-plan choice: some free/admin, some need payment.</summary>
    Hybrid = 2,
}

/// <summary>Stripe Connected Account onboarding status.</summary>
public enum ConnectedAccountStatus
{
    /// <summary>No Stripe account created.</summary>
    None = 0,

    /// <summary>Onboarding started but not completed.</summary>
    Pending = 1,

    /// <summary>Fully onboarded, charges + payouts enabled.</summary>
    Active = 2,

    /// <summary>Some restrictions (e.g., missing documents).</summary>
    Restricted = 3,

    /// <summary>Disabled by platform admin.</summary>
    Deactivated = 4,
}

/// <summary>Payout schedule for connected accounts.</summary>
public enum PayoutSchedule
{
    /// <summary>Stripe's automatic schedule (typically T+2).</summary>
    Automatic = 0,

    /// <summary>Manual payout via dashboard/API.</summary>
    Manual = 1,

    /// <summary>Weekly payouts.</summary>
    Weekly = 2,

    /// <summary>Monthly payouts.</summary>
    Monthly = 3,
}
