using Core.Domain.Enums;

namespace Core.Domain.Events;

/// <summary>
/// Versioned outbox fact emitted when a reservation establishes a commercial commitment under
/// <see cref="CommercialSettlementMode"/>. Carries strictly allowlisted identifiers, amounts,
/// and UTC timestamps (zero PII, zero secrets).
/// </summary>
public sealed record ReservationCommercialCommitmentCreatedEvent(
    Guid TenantId,
    Guid ReservationId,
    string ReservationNumber,
    Guid CustomerContactId,
    Guid PayerContactId,
    Guid ResourceId,
    Guid? FacilityResourceProfileId,
    Guid? BranchId,
    Guid? SiteId,
    Guid? DepartmentId,
    Guid? PriceSnapshotId,
    CommercialSettlementMode SettlementMode,
    string? CurrencyCode,
    decimal? TotalAmount,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    string SourceEntityTypeKey,
    string IdempotencyKey,
    int SchemaVersion = 1
) : DomainEvent;

/// <summary>
/// Versioned outbox fact emitted when an operator confirms external settlement for a reservation
/// with an explicit external reference.
/// </summary>
public sealed record ReservationExternalSettlementConfirmedEvent(
    Guid TenantId,
    Guid ReservationId,
    string ReservationNumber,
    Guid? BranchId,
    Guid? SiteId,
    string ExternalSettlementReference,
    Guid ConfirmedByActorId,
    DateTime ConfirmedAtUtc,
    int SchemaVersion = 1
) : DomainEvent;

/// <summary>
/// Versioned outbox fact emitted when Academy requests commercial billing for an enrollment.
/// Canonical provenance uses <c>SourceEntityTypeKey = "academy.enrollment"</c> and
/// <c>SourceReference = $"academy-enrollment:{EnrollmentId:N}"</c>.
/// </summary>
public sealed record EnrollmentBillingRequestedEvent(
    Guid TenantId,
    Guid EnrollmentId,
    Guid OfferingId,
    Guid AthleteId,
    Guid CustomerContactId,
    Guid PayerContactId,
    Guid? BranchId,
    Guid? SiteId,
    Guid? DepartmentId,
    Guid? CatalogPriceQuoteId,
    CommercialSettlementMode SettlementMode,
    string CurrencyCode,
    decimal TotalAmount,
    string SourceEntityTypeKey,
    string SourceReference,
    string IdempotencyKey,
    int SchemaVersion = 1
) : DomainEvent;

/// <summary>
/// Versioned outbox fact emitted when Finance materializes a receivable from a commercial commitment.
/// </summary>
public sealed record CommercialCommitmentReceivableMaterializedEvent(
    Guid TenantId,
    Guid InvoiceId,
    string InvoiceNumber,
    Guid CustomerContactId,
    Guid PayerContactId,
    Guid? BranchId,
    Guid? SiteId,
    Guid? DepartmentId,
    string? SourceEntityTypeKey,
    Guid? SourceEntityId,
    string? SourceReference,
    string CurrencyCode,
    decimal TotalAmount,
    DateTime IssuedAtUtc,
    int SchemaVersion = 1
) : DomainEvent;
