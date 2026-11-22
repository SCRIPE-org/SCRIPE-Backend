using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Core.Domain.Enums;

// FENCE: Future Commission
namespace Entitlements.Domain.Entities;

/// <summary>
/// A monthly (or threshold-triggered) commission invoice issued to a tenant
/// for commissions accumulated through non-Connect gateway payments (PayPal / Paymob).
///
/// The platform auto-charges the tenant's Stripe payment method on file.
/// If charge fails â†’ retry up to MaxAutoChargeAttempts over RetryGraceDays.
/// If all retries fail â†’ mark Overdue â†’ dispatch CommissionInvoiceOverdueEvent â†’ suspend tenant.
///
/// Commission rate resolution (same for all gateways, single source of truth):
///   TenantStripeAccount.CommissionRate â†’ ConnectPlatformSettings.GlobalCommissionRate â†’ 0.10m fallback.
/// </summary>
public class CommissionInvoice : AuditableEntity<Guid>
{
    // â”€â”€ Identity â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>The tenant this invoice is for.</summary>
    public Guid TenantId { get; set; }

    /// <summary>Human-readable invoice number. Format: CINV-{YYYY}-{00000}.</summary>
    [MaxLength(50)]
    public string InvoiceNumber { get; set; } = string.Empty;

    /// <summary>Auto-incrementing sequence for generating InvoiceNumber atomically.</summary>
    public int SequenceNumber { get; set; }

    // â”€â”€ Period â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>Start of the billing period covered by this invoice (inclusive).</summary>
    public DateTime PeriodStart { get; set; }

    /// <summary>End of the billing period covered by this invoice (inclusive).</summary>
    public DateTime PeriodEnd { get; set; }

    // â”€â”€ Amounts â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>Sum of all CommissionLedgerEntry.CommissionAmount for this invoice.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalCommission { get; set; }

    /// <summary>Currency of this invoice. Tenants are invoiced in their subscription currency.</summary>
    public Currency Currency { get; set; } = Currency.USD;

    // â”€â”€ Status & Dates â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>Current lifecycle status.</summary>
    public CommissionInvoiceStatus Status { get; set; } = CommissionInvoiceStatus.Draft;

    /// <summary>When payment is due. Set to PeriodEnd + platform grace days upon finalization.</summary>
    public DateTime? DueDate { get; set; }

    /// <summary>When this invoice was successfully paid.</summary>
    public DateTime? PaidAt { get; set; }

    // â”€â”€ Auto-Charge Tracking â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// Which gateway was used to collect the commission.
    /// Default = Stripe (charged against tenant's SaaS subscription card).
    /// Future: can be PayPal Mass Pay or bank transfer.
    /// </summary>
    public PaymentGatewayType ChargeGateway { get; set; } = PaymentGatewayType.Stripe;

    /// <summary>Stripe PaymentIntent ID (pi_xxx) from the auto-charge attempt. Null if not charged yet.</summary>
    [MaxLength(255)]
    public string? ChargeGatewayTxId { get; set; }

    /// <summary>Number of auto-charge attempts made. Incremented on each retry.</summary>
    public int AutoChargeAttempts { get; set; }

    /// <summary>When the most recent auto-charge attempt was made.</summary>
    public DateTime? LastChargeAttemptAt { get; set; }

    /// <summary>Reason for the most recent charge failure (from Stripe decline code).</summary>
    [MaxLength(500)]
    public string? LastChargeFailureReason { get; set; }

    /// <summary>When the next auto-charge retry is scheduled.</summary>
    public DateTime? NextRetryAt { get; set; }

    // â”€â”€ Trigger â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>Why this invoice was generated: Monthly (scheduled) or Threshold (unbilled exceeded limit).</summary>
    public CommissionInvoiceTrigger Trigger { get; set; } = CommissionInvoiceTrigger.Monthly;

    // â”€â”€ Concurrency â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// Optimistic concurrency token. Guards against racing writers — e.g. the enforcement
    /// job marking an invoice Overdue at the same moment a retry or manual waive updates it —
    /// stepping on each other's change. Mirrors CommissionChargeAttempt.ConcurrencyStamp.
    /// </summary>
    [ConcurrencyCheck]
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();

    // â”€â”€ Admin Metadata â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>Admin-only notes (never exposed to tenant).</summary>
    [MaxLength(1000)]
    public new string? Notes { get; set; }

    // â”€â”€ Navigation â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>All ledger entries included in this invoice.</summary>
    public virtual ICollection<CommissionLedgerEntry> LedgerEntries { get; set; } =
        new List<CommissionLedgerEntry>();
}

/// <summary>What triggered the generation of this commission invoice.</summary>
/// <summary>
/// Represents the CommissionInvoiceTrigger type.
/// </summary>
public enum CommissionInvoiceTrigger
{
    /// <summary>Scheduled monthly rollup (1st of the month).</summary>
    Monthly = 0,

    /// <summary>Unbilled commission exceeded the configured threshold (e.g. $50).</summary>
    Threshold = 1,

    /// <summary>Super admin manually triggered invoice generation.</summary>
    Manual = 2,
}
