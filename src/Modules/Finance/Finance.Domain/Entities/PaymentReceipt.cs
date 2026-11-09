using Core.Domain.Abstractions;

namespace Finance.Domain.Entities;

/// <summary>Append-only acknowledgement of a previously recorded payment fact. A receipt never
/// means SCRIPE processed the external card or bank transaction.</summary>
/// <summary>
/// Represents the PaymentReceipt type.
/// </summary>
public sealed class PaymentReceipt : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public Guid RecordedPaymentId { get; set; }
    public string ReceiptNumber { get; set; } = null!;

    [AuditRedacted]
    public string IdempotencyKey { get; set; } = null!;
    public DateTime IssuedAtUtc { get; set; }
    public Guid? IssuedByActorId { get; set; }

    [AuditRedacted]
    public string? AcknowledgementNotes { get; set; }
}
