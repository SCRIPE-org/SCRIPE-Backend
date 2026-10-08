using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Entities;

/// <summary>Immutable line copied from the authoritative quote at snapshot capture time.</summary>
/// <summary>
/// Represents the PriceSnapshotLine type.
/// </summary>
public class PriceSnapshotLine : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public Guid PriceSnapshotId { get; set; }
    public string Description { get; set; } = null!;
    public PriceQuoteLineType LineType { get; set; }
    public decimal Amount { get; set; }
    public int SortOrder { get; set; }
}
