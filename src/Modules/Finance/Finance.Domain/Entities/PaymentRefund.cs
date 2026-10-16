using Core.Domain.Abstractions;

namespace Finance.Domain.Entities;

/// <summary>Explicit operator-recorded return of funds. It is a correction fact, never a delete
/// or edit of the original payment/allocation history.</summary>
/// <summary>
/// Represents the PaymentRefund type.
/// </summary>
public sealed class PaymentRefund : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public Guid RecordedPaymentId { get; set; }
    public Guid CustomerInvoiceId { get; set; }
    public string CurrencyCode { get; set; } = null!;
    public decimal Amount { get; set; }
    public string IdempotencyKey { get; set; } = null!;
    public string Reason { get; set; } = null!;
    public DateTime RefundedAtUtc { get; set; }
    public Guid? RefundedByActorId { get; set; }
    public string? ExternalReference { get; set; }
}
