using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Application.DTOs;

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
public sealed record ReservationOperationalHoldResponse(
    string Id,
    DateTime ExpiresAtUtc);

/// <summary>One append-only lifecycle event. Actor identity is omitted until an approved identity reader exists.</summary>
public sealed record ReservationStatusHistoryResponse(
    ReservationStatus? FromStatus,
    ReservationStatus ToStatus,
    string TransitionCode,
    DateTime OccurredAtUtc,
    string? Reason);
