using Academy.Domain.Enums;
using Core.Domain.Abstractions;
using Core.Domain.Enums;
using Core.Domain.Primitives;

namespace Academy.Domain.Entities;

/// <summary>
/// Sovereign governed enrollment with atomic capacity reservation,
/// optional CatalogPricing commercial quote snapshot, and capability-aware billing settlement
/// (<see cref="CommercialSettlementMode.NativeFinance"/>,
/// <see cref="CommercialSettlementMode.ExternalSettlement"/>, or
/// <see cref="CommercialSettlementMode.FreeNonCommercial"/>).
/// </summary>
public sealed partial class AcademyEnrollment : AggregateRoot<Guid>, ITenantAwareEntity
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

    // Finance Handoff & Billing Status (accounting truth owned by Finance when NativeFinance)
    public BillingStatus BillingStatus { get; set; } = BillingStatus.Unbilled;
    public string? FinanceInvoiceReference { get; set; }
    public DateTimeOffset? InvoicedAt { get; set; }
    public DateTimeOffset? PaidAt { get; set; }

    /// <summary>Authoritative commercial settlement mode resolved for this enrollment.</summary>
    public CommercialSettlementMode SettlementMode { get; set; } =
        CommercialSettlementMode.NativeFinance;

    /// <summary>External settlement confirmation state when <see cref="SettlementMode"/> is <see cref="CommercialSettlementMode.ExternalSettlement"/>.</summary>
    public ExternalSettlementStatus ExternalSettlementStatus { get; set; } =
        ExternalSettlementStatus.NotApplicable;

    /// <summary>Operator-supplied external accounting or POS settlement reference (max 200 characters).</summary>
    public string? ExternalSettlementReference { get; set; }

    /// <summary>UTC timestamp when external settlement was explicitly confirmed.</summary>
    public DateTime? ExternalSettlementConfirmedAtUtc { get; set; }

    /// <summary>Identifier of the actor who confirmed external settlement.</summary>
    public Guid? ExternalSettlementConfirmedByActorId { get; set; }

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
