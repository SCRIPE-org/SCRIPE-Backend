namespace Venue.Application.DTOs;

/// <summary>A working window for a resource on the calendar.</summary>
public sealed record OperationsCalendarWorkingWindowResponse(
    DayOfWeek DayOfWeek,
    TimeOnly StartLocal,
    TimeOnly EndLocal,
    int? CapacityOverride
);
