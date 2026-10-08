using Core.Domain.Abstractions;

namespace Finance.Domain.Entities;

/// <summary>
/// Represents the PaymentAllocation type.
/// </summary>
public class PaymentAllocation : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public Guid PaymentId { get; set; }
    public Guid InvoiceId { get; set; }
    public decimal Amount { get; set; }
    public DateTime AllocatedAtUtc { get; set; }
    public string IdempotencyKey { get; set; } = null!;
}
