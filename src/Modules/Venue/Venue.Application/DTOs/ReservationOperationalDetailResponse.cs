using Venue.Domain.Entities;

namespace Venue.Application.DTOs;

/// <summary>
/// RSB-owned operational truth for one reservation. Cross-module identities remain encrypted ids;
/// Party and Facility data are deliberately composed outside this module.
/// </summary>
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
    IReadOnlyList<ReservationStatusHistoryResponse> History);

/// <summary>A currently live active hold. Technical idempotency data is not exposed.</summary>
/// <summary>
/// Represents the ReservationOperationalHoldResponse type.
/// </summary>
public sealed record ReservationOperationalHoldResponse(
    string Id,
    DateTime ExpiresAtUtc);

/// <summary>One append-only lifecycle event. Actor identity is omitted until an approved identity reader exists.</summary>
/// <summary>
/// Represents the ReservationStatusHistoryResponse type.
/// </summary>
public sealed record ReservationStatusHistoryResponse(
    ReservationStatus? FromStatus,
    ReservationStatus ToStatus,
    string TransitionCode,
    DateTime OccurredAtUtc,
    string? Reason);
