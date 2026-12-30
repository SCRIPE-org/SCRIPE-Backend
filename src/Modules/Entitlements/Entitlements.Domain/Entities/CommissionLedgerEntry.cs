using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Core.Domain.Enums;

// FENCE: Future Commission
namespace Entitlements.Domain.Entities;

/// <summary>
/// Records a single commission owed to the platform from a user-to-tenant payment
/// processed via a non-Connect gateway (PayPal or Paymob).
///
/// Lifecycle: Unbilled → Invoiced (when included in CommissionInvoice) → Paid / Waived / WriteOff.
///
/// For Stripe Connect payments, commissions are collected instantly via application_fee_amount
/// and recorded in PlatformCommission. This entity is ONLY for post-billing gateway flows.
/// </summary>
public class CommissionLedgerEntry : AuditableEntity<Guid>
{
    // ── References ──────────────────────────────────────────────────────────────

    /// <summary>The tenant whose user made the payment.</summary>
    public Guid TenantId { get; set; }

    /// <summary>The CustomerAccountSubscription that generated this commission.</summary>
    public Guid CustomerAccountSubscriptionId { get; set; }

    /// <summary>FK to the PaymentTransaction recorded for this user payment.</summary>
    public Guid? PaymentTransactionId { get; set; }

    /// <summary>FK to CommissionInvoice once this entry is invoiced. Null while Unbilled.</summary>
    public Guid? CommissionInvoiceId { get; set; }

    // ── Gateway ──────────────────────────────────────────────────────────────────

    /// <summary>Which gateway processed the user payment (PayPal or Paymob).</summary>
    public PaymentGatewayType Gateway { get; set; }

    /// <summary>Gateway-specific transaction ID for reconciliation and deduplication.</summary>
    [Required]
    [MaxLength(255)]
    public string GatewayTransactionId { get; set; } = string.Empty;

    // ── Financials ────────────────────────────────────────────────────────────────

    /// <summary>Full amount paid by the user (what arrived in the tenant's account).</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal GrossAmount { get; set; }

    /// <summary>Commission rate applied at the time of payment (e.g. 0.10 = 10%).</summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal CommissionRate { get; set; }

    /// <summary>Platform commission = GrossAmount * CommissionRate.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal CommissionAmount { get; set; }

    /// <summary>ISO 4217 currency code. Should match the tenant's billing currency.</summary>
    public Currency Currency { get; set; }

    // ── Status ────────────────────────────────────────────────────────────────────

    /// <summary>Current lifecycle status of this ledger entry.</summary>
    public CommissionLedgerStatus Status { get; set; } = CommissionLedgerStatus.Unbilled;

    /// <summary>User notes — used when waiving or writing off a commission.</summary>
    [MaxLength(1000)]
    public new string? Notes { get; set; }

    // ── Navigation ────────────────────────────────────────────────────────────────

    /// <summary>The commission invoice this entry was included in. Null while Unbilled.</summary>
    public virtual CommissionInvoice? CommissionInvoice { get; set; }
}
