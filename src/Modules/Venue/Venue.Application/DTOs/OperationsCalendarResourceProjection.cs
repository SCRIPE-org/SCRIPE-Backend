namespace Venue.Application.DTOs;

/// <summary>Resource projection with authoritative booking slot policy and working windows.</summary>
public sealed record OperationsCalendarResourceProjection(
    string ResourceId,
    string Name,
    BookingSlotPolicyResponse? SlotPolicy,
    IReadOnlyList<OperationsCalendarWorkingWindowResponse> WorkingWindows
);
