using Core.Domain.Enums;
using Venue.Domain.Entities;

namespace Venue.Application.DTOs;

/// <summary>
/// RSB-owned operational truth for one reservation. Cross-module identities remain encrypted ids;
/// Party and Facility data are deliberately composed outside this module.
/// </summary>
/// <param name="Id">Encrypted reservation identifier.</param>
/// <param name="ReservationNumber">Human-readable reservation reference number.</param>
/// <param name="Status">Current lifecycle status of the reservation.</param>
/// <param name="ResourceId">Encrypted resource identifier assigned to the reservation.</param>
/// <param name="RequestedStartUtc">Scheduled reservation start timestamp in UTC.</param>
/// <param name="RequestedEndUtc">Scheduled reservation end timestamp in UTC.</param>
/// <param name="Quantity">Reserved unit quantity.</param>
/// <param name="CustomerPartyId">Encrypted customer party identifier.</param>
/// <param name="PayerPartyId">Encrypted payer party identifier.</param>
/// <param name="PriceSnapshotId">Optional encrypted price snapshot identifier.</param>
/// <param name="CreatedAt">UTC timestamp when the reservation was created.</param>
/// <param name="ModifiedAt">Optional UTC timestamp when the reservation was last modified.</param>
/// <param name="AsOfUtc">UTC timestamp when this operational snapshot was assembled.</param>
/// <param name="ActiveHold">Currently live booking hold, if any.</param>
/// <param name="History">Append-only reservation status transition history.</param>
public sealed record ReservationOperationalDetailResponse(
    string Id,
    string ReservationNumber,
    ReservationStatus Status,
    string ResourceId,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    int Quantity,
    string CustomerPartyId,
    string PayerPartyId,
    string? PriceSnapshotId,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    DateTime AsOfUtc,
    ReservationOperationalHoldResponse? ActiveHold,
    IReadOnlyList<ReservationStatusHistoryResponse> History,
    CommercialSettlementMode SettlementMode = CommercialSettlementMode.NativeFinance,
    ExternalSettlementStatus ExternalSettlementStatus = ExternalSettlementStatus.NotApplicable,
    string? ExternalSettlementReference = null,
    DateTime? ExternalSettlementConfirmedAtUtc = null
);
