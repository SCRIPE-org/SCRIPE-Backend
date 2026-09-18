using Core.Domain.Abstractions;

namespace Finance.Domain.Entities;

/// <summary>
/// Immutable corrective financial fact created from a later, bound CatalogPricing snapshot. It
/// never rewrites the original invoice lines or triggers a refund; any return of funds remains an
/// explicit PaymentRefund operation.
/// </summary>
public sealed class CustomerInvoiceAdjustment : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public Guid CustomerInvoiceId { get; set; }
    public Guid PreviousPriceSnapshotId { get; set; }
    public Guid ReplacementPriceSnapshotId { get; set; }
    public decimal Amount { get; set; }
    public string TransitionCode { get; set; } = null!;
    public DateTime AdjustedAtUtc { get; set; }
    public Guid? AdjustedByActorId { get; set; }
}
