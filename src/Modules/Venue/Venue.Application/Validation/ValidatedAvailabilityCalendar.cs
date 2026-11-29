using Venue.Application.DTOs;

namespace Venue.Application.Validation;

internal sealed record ValidatedAvailabilityCalendar(
    DateTime EffectiveFromUtc,
    DateTime? EffectiveToUtc,
    IReadOnlyList<AvailabilityWindowInput> NormalizedWindows
);
