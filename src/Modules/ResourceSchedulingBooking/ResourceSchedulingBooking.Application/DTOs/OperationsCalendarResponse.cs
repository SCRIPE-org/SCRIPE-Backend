using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Application.DTOs;

/// <summary>Bounded day projection for the operator resource×time calendar.</summary>
public sealed record OperationsCalendarResponse(
    DateOnly DateLocal,
    string TimeZoneId,
    DateTime FromUtc,
    DateTime ToUtc,
    DateTime AsOfUtc,
    bool IsTruncated,
    IReadOnlyList<OperationsCalendarBlockResponse> Blocks);

/// <summary>One capacity-occupying reservation block. Cross-module values remain encrypted IDs.</summary>
public sealed record OperationsCalendarBlockResponse(
    string ReservationId,
    string ReservationNumber,
    string ResourceId,
    ReservationStatus Status,
    DateTime StartUtc,
    DateTime EndUtc,
    int Quantity,
    string CustomerPartyId,
    DateTime? HoldExpiresAtUtc);
