using Venue.Domain.Entities;

namespace Venue.Application.DTOs;

/// <summary>Bounded day projection for the operator resourceÃ—time calendar.</summary>
/// <summary>
/// Represents the OperationsCalendarResponse type.
/// </summary>
public sealed record OperationsCalendarResponse(
    DateOnly DateLocal,
    string TimeZoneId,
    DateTime FromUtc,
    DateTime ToUtc,
    DateTime AsOfUtc,
    bool IsTruncated,
    IReadOnlyList<OperationsCalendarBlockResponse> Blocks,
    IReadOnlyList<OperationsCalendarResourceProjection>? Resources = null,
    IReadOnlyList<OperationsCalendarClosureResponse>? Closures = null
);

/// <summary>One capacity-occupying reservation block. Cross-module values remain encrypted IDs.</summary>
/// <summary>
/// Represents the OperationsCalendarBlockResponse type.
/// </summary>
public sealed record OperationsCalendarBlockResponse(
    string ReservationId,
    string ReservationNumber,
    string ResourceId,
    ReservationStatus Status,
    DateTime StartUtc,
    DateTime EndUtc,
    int Quantity,
    string CustomerPartyId,
    DateTime? HoldExpiresAtUtc
);

/// <summary>Resource projection with authoritative booking slot policy and working windows.</summary>
/// <summary>
/// Represents the OperationsCalendarResourceProjection type.
/// </summary>
public sealed record OperationsCalendarResourceProjection(
    string ResourceId,
    string Name,
    BookingSlotPolicyResponse? SlotPolicy,
    IReadOnlyList<OperationsCalendarWorkingWindowResponse> WorkingWindows
);

/// <summary>A working window for a resource on the calendar.</summary>
/// <summary>
/// Represents the OperationsCalendarWorkingWindowResponse type.
/// </summary>
public sealed record OperationsCalendarWorkingWindowResponse(
    DayOfWeek DayOfWeek,
    TimeOnly StartLocal,
    TimeOnly EndLocal,
    int? CapacityOverride
);

/// <summary>Authoritative closure interval (blackout, maintenance, exception) on the calendar.</summary>
/// <summary>
/// Represents the OperationsCalendarClosureResponse type.
/// </summary>
public sealed record OperationsCalendarClosureResponse(
    string ResourceId,
    string ClosureType,
    DateTime StartUtc,
    DateTime EndUtc,
    string Reason,
    bool IsHardBlock
);
