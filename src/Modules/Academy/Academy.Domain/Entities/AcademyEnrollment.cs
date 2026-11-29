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

    /// <summary>
    /// Explicit payer Party in PartyKernel (may differ from Guardian or Athlete).
    /// </summary>
    public Guid? PayerPartyId { get; set; }

    /// <summary>
    /// Optional linked tryout/trial that qualified this enrollment.
    /// </summary>
    public Guid? TrialId { get; set; }

    public DateOnly EnrollmentDate { get; set; }

    /// <summary>
    /// Enrollment state machine. Does not transition to Active immediately upon creation;
    /// requires commercial clearance or explicit admin authorization.
    /// </summary>
    public EnrollmentStatus Status { get; set; } = EnrollmentStatus.PendingFinance;

    // Commercial Quote Snapshot (CatalogPricing reference - immutable)
    public Guid? CatalogPriceId { get; set; }
    public decimal PriceAmount { get; set; }
    public string PriceCurrency { get; set; } = "SAR";

    // Finance Handoff & Billing Status (accounting truth owned by Finance)
    public BillingStatus BillingStatus { get; set; } = BillingStatus.Unbilled;
    public string? FinanceInvoiceReference { get; set; }
    public DateTimeOffset? InvoicedAt { get; set; }
    public DateTimeOffset? PaidAt { get; set; }

    /// <summary>
    /// Operational enrollment notes.
    /// </summary>
    [AuditRedacted]
    public new string? Notes { get; set; }

    /// <summary>
    /// Indicates whether this enrollment was created under an authorized age override (playing up).
    /// </summary>
    public bool IsAgeOverride { get; set; }
}
