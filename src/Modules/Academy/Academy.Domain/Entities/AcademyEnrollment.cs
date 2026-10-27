using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Academy.Domain.Enums;

namespace Academy.Domain.Entities;

/// <summary>
/// Sovereign governed enrollment with atomic capacity reservation,
/// immutable CatalogPricing commercial quote snapshot, and asynchronous Finance obligation handoff.
/// </summary>
public sealed class AcademyEnrollment : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public Guid AthleteId { get; set; }
    public Guid OfferingId { get; set; }

    public DateOnly EnrollmentDate { get; set; }
    public EnrollmentStatus Status { get; set; } = EnrollmentStatus.Review;

    // Commercial Quote Snapshot (CatalogPricing reference - immutable)
    public Guid? CatalogPriceId { get; set; }
    public decimal PriceAmount { get; set; }
    public string PriceCurrency { get; set; } = "SAR";

    // Finance Handoff & Billing Status
    public BillingStatus BillingStatus { get; set; } = BillingStatus.Unbilled;
    public string? FinanceInvoiceReference { get; set; }
    public DateTimeOffset? InvoicedAt { get; set; }
    public DateTimeOffset? PaidAt { get; set; }
}
