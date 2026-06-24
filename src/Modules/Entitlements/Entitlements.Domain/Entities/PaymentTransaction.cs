using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Core.Domain.Enums;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Records each payment attempt/success/failure against an invoice.
/// Enables full audit trail of all payment interactions with the gateway.
/// </summary>
public class PaymentTransaction : AuditableEntity<Guid>
{
    /// <summary>The invoice this transaction is for (null for standalone events like payment_intent.succeeded).</summary>
    public Guid? InvoiceId { get; set; }

    /// <summary>The tenant making the payment.</summary>
    public Guid TenantId { get; set; }

    // ── Gateway Info ──

    /// <summary>Which payment gateway processed this transaction.</summary>
    public PaymentGatewayType Gateway { get; set; } = PaymentGatewayType.Stripe;

    /// <summary>Gateway-specific transaction ID (e.g., Stripe PaymentIntent ID pi_xxx).</summary>
    [MaxLength(255)]
    public string? GatewayTransactionId { get; set; }

    /// <summary>Gateway-specific customer ID (e.g., Stripe cus_xxx).</summary>
    [MaxLength(255)]
    public string? GatewayCustomerId { get; set; }

    // ── Amount ──

    /// <summary>Amount of this transaction in the specified currency.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal Amount { get; set; }

    /// <summary>Currency of this transaction.</summary>
    public Currency Currency { get; set; } = Currency.USD;

    // ── Status ──

    /// <summary>Current transaction status.</summary>
    public TransactionStatus Status { get; set; } = TransactionStatus.Pending;

    /// <summary>Reason for failure (if Status == Failed).</summary>
    [MaxLength(1000)]
    public string? FailureReason { get; set; }

    /// <summary>Raw gateway response JSON (truncated to 4000 chars for debugging).</summary>
    [MaxLength(4000)]
    public string? GatewayResponse { get; set; }

    // ── Timestamps ──

    /// <summary>When the gateway processed this transaction.</summary>
    public DateTime? ProcessedAt { get; set; }

    /// <summary>When the refund was processed (if Status == Refunded).</summary>
    public DateTime? RefundedAt { get; set; }

    // ── Navigation ──

    /// <summary>The parent invoice (null for standalone audit transactions).</summary>
    public virtual Invoice? Invoice { get; set; }
}
