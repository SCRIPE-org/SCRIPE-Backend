using Venue.Application.Commands;

namespace Venue.Application.DTOs;

/// <summary>
/// One weekly recurring opening window submitted as part of <see cref="DefineAvailabilityCommand"/>.
/// </summary>
public sealed record AvailabilityWindowInput(
    DayOfWeek DayOfWeek,
    TimeOnly StartLocal,
    TimeOnly EndLocal,
    int? CapacityOverride
);
