using Core.Domain.Enums;
using Core.Domain.Events;

namespace Core.Application.Events;

/// <summary>
/// Strictly allowlisted commercial commitment payload projected from outbox domain events.
/// Contains only canonical identifiers, settlement metadata, amounts, currency, and UTC timestamps;
/// never carries PII (names, emails, phones, free-form notes), client replay tokens, or secrets.
/// </summary>
public sealed record CommercialCommitmentOutboxPayload(
    string EventType,
    int SchemaVersion,
    Guid EventId,
    DateTime OccurredOnUtc,
    Guid TenantId,
    string SourceEntityTypeKey,
    Guid SourceEntityId,
    string? DocumentNumber,
    CommercialSettlementMode? SettlementMode,
    string? CurrencyCode,
    decimal? TotalAmount,
    Guid? CustomerContactId,
    Guid? PayerContactId,
    Guid? BranchId,
    Guid? SiteId,
    Guid? DepartmentId,
    Guid? ResourceId,
    Guid? FacilityResourceProfileId,
    Guid? PriceSnapshotId,
    Guid? CatalogPriceQuoteId,
    string? SourceReference,
    string? ExternalSettlementReference,
    Guid? ConfirmedByActorId,
    DateTime? ConfirmedAtUtc,
    DateTime? IssuedAtUtc,
    DateTime? RequestedStartUtc,
    DateTime? RequestedEndUtc
);

/// <summary>
/// Explicit, reflection-free projector mapping commercial commitment outbox events to
/// strictly allowlisted payloads.
/// </summary>
public static class CommercialCommitmentPayloadProjector
{
    public static bool TryProjectAllowlistedPayload(
        IDomainEvent domainEvent,
        out CommercialCommitmentOutboxPayload? payload
    )
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        payload = domainEvent switch
        {
            ReservationCommercialCommitmentCreatedEvent e => new CommercialCommitmentOutboxPayload(
                EventType: "commercial.reservation-commitment.created",
                SchemaVersion: e.SchemaVersion,
                EventId: e.EventId,
                OccurredOnUtc: e.OccurredOn,
                TenantId: e.TenantId,
                SourceEntityTypeKey: e.SourceEntityTypeKey,
                SourceEntityId: e.ReservationId,
                DocumentNumber: e.ReservationNumber,
                SettlementMode: e.SettlementMode,
                CurrencyCode: e.CurrencyCode,
                TotalAmount: e.TotalAmount,
                CustomerContactId: e.CustomerContactId,
                PayerContactId: e.PayerContactId,
                BranchId: e.BranchId,
                SiteId: e.SiteId,
                DepartmentId: e.DepartmentId,
                ResourceId: e.ResourceId,
                FacilityResourceProfileId: e.FacilityResourceProfileId,
                PriceSnapshotId: e.PriceSnapshotId,
                CatalogPriceQuoteId: null,
                SourceReference: null,
                ExternalSettlementReference: null,
                ConfirmedByActorId: null,
                ConfirmedAtUtc: null,
                IssuedAtUtc: null,
                RequestedStartUtc: e.RequestedStartUtc,
                RequestedEndUtc: e.RequestedEndUtc
            ),
            ReservationExternalSettlementConfirmedEvent e => new CommercialCommitmentOutboxPayload(
                EventType: "commercial.reservation-external-settlement.confirmed",
                SchemaVersion: e.SchemaVersion,
                EventId: e.EventId,
                OccurredOnUtc: e.OccurredOn,
                TenantId: e.TenantId,
                SourceEntityTypeKey: "venue.reservation",
                SourceEntityId: e.ReservationId,
                DocumentNumber: e.ReservationNumber,
                SettlementMode: CommercialSettlementMode.ExternalSettlement,
                CurrencyCode: null,
                TotalAmount: null,
                CustomerContactId: null,
                PayerContactId: null,
                BranchId: e.BranchId,
                SiteId: e.SiteId,
                DepartmentId: null,
                ResourceId: null,
                FacilityResourceProfileId: null,
                PriceSnapshotId: null,
                CatalogPriceQuoteId: null,
                SourceReference: null,
                ExternalSettlementReference: e.ExternalSettlementReference,
                ConfirmedByActorId: e.ConfirmedByActorId,
                ConfirmedAtUtc: e.ConfirmedAtUtc,
                IssuedAtUtc: null,
                RequestedStartUtc: null,
                RequestedEndUtc: null
            ),
            EnrollmentBillingRequestedEvent e => new CommercialCommitmentOutboxPayload(
                EventType: "commercial.enrollment-billing.requested",
                SchemaVersion: e.SchemaVersion,
                EventId: e.EventId,
                OccurredOnUtc: e.OccurredOn,
                TenantId: e.TenantId,
                SourceEntityTypeKey: e.SourceEntityTypeKey,
                SourceEntityId: e.EnrollmentId,
                DocumentNumber: null,
                SettlementMode: e.SettlementMode,
                CurrencyCode: e.CurrencyCode,
                TotalAmount: e.TotalAmount,
                CustomerContactId: e.CustomerContactId,
                PayerContactId: e.PayerContactId,
                BranchId: e.BranchId,
                SiteId: e.SiteId,
                DepartmentId: e.DepartmentId,
                ResourceId: null,
                FacilityResourceProfileId: null,
                PriceSnapshotId: null,
                CatalogPriceQuoteId: e.CatalogPriceQuoteId,
                SourceReference: e.SourceReference,
                ExternalSettlementReference: null,
                ConfirmedByActorId: null,
                ConfirmedAtUtc: null,
                IssuedAtUtc: null,
                RequestedStartUtc: null,
                RequestedEndUtc: null
            ),
            CommercialCommitmentReceivableMaterializedEvent e =>
                new CommercialCommitmentOutboxPayload(
                    EventType: "commercial.receivable.materialized",
                    SchemaVersion: e.SchemaVersion,
                    EventId: e.EventId,
                    OccurredOnUtc: e.OccurredOn,
                    TenantId: e.TenantId,
                    SourceEntityTypeKey: e.SourceEntityTypeKey ?? "finance.customer-invoice",
                    SourceEntityId: e.SourceEntityId ?? e.InvoiceId,
                    DocumentNumber: e.InvoiceNumber,
                    SettlementMode: CommercialSettlementMode.NativeFinance,
                    CurrencyCode: e.CurrencyCode,
                    TotalAmount: e.TotalAmount,
                    CustomerContactId: e.CustomerContactId,
                    PayerContactId: e.PayerContactId,
                    BranchId: e.BranchId,
                    SiteId: e.SiteId,
                    DepartmentId: e.DepartmentId,
                    ResourceId: null,
                    FacilityResourceProfileId: null,
                    PriceSnapshotId: null,
                    CatalogPriceQuoteId: null,
                    SourceReference: e.SourceReference,
                    ExternalSettlementReference: null,
                    ConfirmedByActorId: null,
                    ConfirmedAtUtc: null,
                    IssuedAtUtc: e.IssuedAtUtc,
                    RequestedStartUtc: null,
                    RequestedEndUtc: null
                ),
            ReservationCommercialSnapshotBoundEvent e => new CommercialCommitmentOutboxPayload(
                EventType: "commercial.reservation-snapshot.bound",
                SchemaVersion: 1,
                EventId: e.EventId,
                OccurredOnUtc: e.OccurredOn,
                TenantId: e.TenantId,
                SourceEntityTypeKey: "venue.reservation",
                SourceEntityId: e.ReservationId,
                DocumentNumber: null,
                SettlementMode: e.SettlementMode,
                CurrencyCode: null,
                TotalAmount: null,
                CustomerContactId: e.CustomerContactId,
                PayerContactId: e.PayerContactId,
                BranchId: e.BranchId,
                SiteId: e.SiteId,
                DepartmentId: e.DepartmentId,
                ResourceId: e.SchedulableResourceId,
                FacilityResourceProfileId: e.FacilityResourceProfileId,
                PriceSnapshotId: e.PriceSnapshotId,
                CatalogPriceQuoteId: null,
                SourceReference: null,
                ExternalSettlementReference: null,
                ConfirmedByActorId: null,
                ConfirmedAtUtc: null,
                IssuedAtUtc: null,
                RequestedStartUtc: null,
                RequestedEndUtc: null
            ),
            _ => null,
        };

        return payload is not null;
    }
}
