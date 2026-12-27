using Core.Domain.Enums;
using Venue.Domain.Entities;

namespace Venue.Application.DTOs;

/// <summary>Response DTO for reservation list (GET list). Contact ids are omitted — fetch by ID for the full booking detail.</summary>
public sealed record ReservationListResponse(
    string Id,
    string ReservationNumber,
    ReservationStatus Status,
    string ResourceId,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    int Quantity,
    DateTime CreatedAt,
    CommercialSettlementMode SettlementMode = CommercialSettlementMode.NativeFinance,
    ExternalSettlementStatus ExternalSettlementStatus = ExternalSettlementStatus.NotApplicable,
    string? ExternalSettlementReference = null,
    DateTime? ExternalSettlementConfirmedAtUtc = null
);
