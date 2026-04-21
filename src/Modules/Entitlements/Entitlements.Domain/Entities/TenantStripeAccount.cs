using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Represents a tenant's Stripe Connect Express account.
/// Each tenant can have at most one connected Stripe account.
/// Used for marketplace payment splitting: tenant receives net revenue,
/// platform collects commission via application_fee_amount.
/// </summary>
public class TenantStripeAccount : AuditableEntity<Guid>
{
    // ── Core Identity ──

    /// <summary>FK → Tenant (unique — one Stripe account per tenant).</summary>
    public Guid TenantId { get; set; }

    /// <summary>Stripe Connect account ID (acct_xxx).</summary>
    [Required]
    [MaxLength(255)]
    public string StripeAccountId { get; set; } = string.Empty;

    /// <summary>Type of Stripe Connect account (Express recommended).</summary>
    public StripeAccountType AccountType { get; set; } = StripeAccountType.Express;

    // ── Onboarding Status ──

    /// <summary>Current onboarding lifecycle status.</summary>
    public ConnectOnboardingStatus OnboardingStatus { get; set; } = ConnectOnboardingStatus.NotStarted;

    /// <summary>Whether the account can accept charges (set by Stripe via webhook).</summary>
    public bool ChargesEnabled { get; set; }

    /// <summary>Whether the account can receive payouts (set by Stripe via webhook).</summary>
    public bool PayoutsEnabled { get; set; }

    /// <summary>When onboarding was fully completed (ChargesEnabled + PayoutsEnabled = true).</summary>
    public DateTime? OnboardingCompletedAt { get; set; }

    /// <summary>Reason if Stripe has restricted/disabled the account.</summary>
    [MaxLength(1000)]
    public string? DisabledReason { get; set; }

    // ── Configuration ──

    /// <summary>Default currency for this Connect account (e.g. "usd").</summary>
    [MaxLength(3)]
    public string? DefaultCurrency { get; set; }

    /// <summary>Country of the Connect account (e.g. "US", "GB").</summary>
    [MaxLength(2)]
    public string? Country { get; set; }

    /// <summary>
    /// Per-tenant commission rate override (0.00–1.00).
    /// Null = use edition-level or global default rate.
    /// Resolution chain: TenantOverride → EditionRate → GlobalDefault.
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal? CommissionRate { get; set; }

    /// <summary>Payout delay in days (default 7 — industry standard fraud protection).</summary>
    public int PayoutDelayDays { get; set; } = 7;

    // ── Tracking ──

    /// <summary>When the last payout was sent to this tenant's bank account.</summary>
    public DateTime? LastPayoutAt { get; set; }

    /// <summary>Lifetime total payouts amount sent to this tenant.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalPayoutsAmount { get; set; }

    /// <summary>Lifetime total number of payouts.</summary>
    public int TotalPayoutsCount { get; set; }

    // ── Computed Helpers (not persisted) ──

    /// <summary>True if the account is fully onboarded and can accept payments.</summary>
    public bool IsFullyOnboarded => OnboardingStatus == ConnectOnboardingStatus.Complete
                                    && ChargesEnabled && PayoutsEnabled;
}
