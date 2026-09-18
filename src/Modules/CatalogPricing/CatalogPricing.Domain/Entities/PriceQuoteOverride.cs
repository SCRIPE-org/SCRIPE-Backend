using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Entities;

/// <summary>
/// Immutable audit record for a deliberate operator adjustment to a provisional quote. The
/// original calculated quote lines remain untouched; the quote receives one explicit adjustment
/// line and this record preserves the before/after commercial totals, reason, and actor.
/// </summary>
public class PriceQuoteOverride : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public Guid PriceQuoteId { get; set; }
    public decimal OriginalGrandTotal { get; set; }
    public decimal AdjustmentAmount { get; set; }
    public decimal OverriddenGrandTotal { get; set; }
    public string Reason { get; set; } = null!;
    public Guid ActorId { get; set; }
    public DateTime AppliedAtUtc { get; set; }
    public string IdempotencyKey { get; set; } = null!;
}
