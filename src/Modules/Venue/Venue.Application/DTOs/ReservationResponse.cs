using Core.Domain.Enums;
using Venue.Domain.Entities;

namespace Venue.Application.DTOs;

/// <summary>
/// Response DTO for reservation details (GET by ID). Customer/booker/payer are cross-module Contact
/// ids (Semantic Separations §4.1) — encrypted like any other id-shaped field, never resolved to
/// a Contact's name/details here (that is a Contact Kernel read, out of this endpoint's scope).
/// </summary>
public sealed record ReservationResponse(
    string Id,
    string ReservationNumber,
    ReservationStatus Status,
    string ResourceId,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    int Quantity,
    string CustomerContactId,
    string BookerContactId,
    string PayerContactId,
    string? PriceSnapshotId,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    CommercialSettlementMode SettlementMode = CommercialSettlementMode.NativeFinance,
    ExternalSettlementStatus ExternalSettlementStatus = ExternalSettlementStatus.NotApplicable,
    string? ExternalSettlementReference = null,
    DateTime? ExternalSettlementConfirmedAtUtc = null
);
