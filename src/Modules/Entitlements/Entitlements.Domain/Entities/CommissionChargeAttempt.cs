using System.ComponentModel.DataAnnotations;
using Core.Domain.Enums;

// FENCE: Future Commission
namespace Entitlements.Domain.Entities;

/// <summary>
/// Durable record for one provider charge attempt against a commission invoice.
/// Row commits before any remote charge and reconciles after uncertain outcomes.
/// </summary>
public class CommissionChargeAttempt : AuditableEntity<Guid>
{
    /// <summary>Tenant owning commission invoice.</summary>
    public Guid TenantId { get; set; }

    /// <summary>Commission invoice being collected.</summary>
    public Guid CommissionInvoiceId { get; set; }

    /// <summary>Monotonic attempt number within invoice.</summary>
    public int Sequence { get; set; }

    /// <summary>Gateway selected from tenant's active platform subscription.</summary>
    public PaymentGatewayType Gateway { get; set; }

    /// <summary>Stable provider idempotency key for this exact attempt.</summary>
    [Required]
    [MaxLength(200)]
    public string IdempotencyKey { get; set; } = string.Empty;

    /// <summary>Server-owned amount captured when attempt is reserved.</summary>
    public decimal Amount { get; set; }

    /// <summary>Server-owned ISO currency captured when attempt is reserved.</summary>
    public Currency Currency { get; set; }

    /// <summary>Current durable attempt state.</summary>
    public CommissionChargeAttemptStatus Status { get; set; }

    /// <summary>Paymob order ID or equivalent provider order reference.</summary>
    [MaxLength(255)]
    public string? GatewayOrderId { get; set; }

    /// <summary>Provider transaction ID after one is known.</summary>
    [MaxLength(255)]
    public string? GatewayTransactionId { get; set; }

    /// <summary>Sanitized operational reason for failure or manual review.</summary>
    [MaxLength(1000)]
    public string? FailureReason { get; set; }

    /// <summary>UTC time immediately before remote charge request.</summary>
    public DateTime? ChargeStartedAt { get; set; }

    /// <summary>UTC time of latest provider read-back.</summary>
    public DateTime? LastReconciledAt { get; set; }

    /// <summary>UTC time when attempt reached confirmed terminal state.</summary>
    public DateTime? CompletedAt { get; set; }

    /// <summary>Optimistic concurrency token for competing workers.</summary>
    [ConcurrencyCheck]
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();

    /// <summary>Parent commission invoice.</summary>
    public virtual CommissionInvoice CommissionInvoice { get; set; } = default!;
}

/// <summary>Durable lifecycle for commission gateway charge attempt.</summary>
/// <summary>
/// Represents the CommissionChargeAttemptStatus type.
/// </summary>
public enum CommissionChargeAttemptStatus
{
    /// <summary>Local row committed; no provider object created.</summary>
    Reserved = 0,

    /// <summary>Provider order created and durably stored.</summary>
    OrderCreated = 1,

    /// <summary>Remote charge may have started; reconciliation required after interruption.</summary>
    Charging = 2,

    /// <summary>Provider confirmed payment success.</summary>
    Succeeded = 3,

    /// <summary>Provider conclusively declined or failed payment.</summary>
    Declined = 4,

    /// <summary>Outcome remains uncertain and must not be blindly recharged.</summary>
    RequiresReview = 5,
}
