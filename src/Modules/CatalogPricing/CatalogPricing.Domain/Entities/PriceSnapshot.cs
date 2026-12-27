using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Entities;

/// <summary>
/// Immutable Catalog-owned commercial commitment. Booking, Contact and Facility references are
/// stable identifiers only; this aggregate never carries cross-module EF relationships.
/// </summary>
public class PriceSnapshot : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public Guid PriceQuoteId { get; set; }
    public Guid OfferingId { get; set; }

    public Guid ReservationId { get; set; }
    public Guid ResourceId { get; set; }
    public Guid PayerContactId { get; set; }

    public int Quantity { get; set; }
    public DateTime RequestedStartUtc { get; set; }
    public DateTime RequestedEndUtc { get; set; }
    public string CurrencyCode { get; set; } = null!;

    public decimal SubtotalAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal RoundingAdjustment { get; set; }
    public decimal GrandTotal { get; set; }

    /// <summary>Stable replay key for the controlled confirmation orchestration.</summary>
    public string CaptureIdempotencyKey { get; set; } = null!;
    public PriceSnapshotStatus Status { get; set; } = PriceSnapshotStatus.PendingBinding;
    public DateTime CapturedAtUtc { get; set; }
    public DateTime? BoundAtUtc { get; set; }
    public Guid? BoundByActorId { get; set; }

    public Guid? BranchId { get; set; }
    public Guid? SiteId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid? FacilityResourceProfileId { get; set; }
    public string? SourceEntityTypeKey { get; set; }
    public Guid? SourceEntityId { get; set; }
}
