using System.ComponentModel.DataAnnotations;
using Venue.Application.Commands;

namespace Venue.Application.DTOs;

/// <summary>
/// Represents the ReplaceAvailabilityCalendarRequest type.
/// </summary>
public sealed record ReplaceAvailabilityCalendarRequest(
    [Required] string TimeZoneId,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo,
    [Required] IReadOnlyList<AvailabilityWindowInput> Windows,
    [Range(1, long.MaxValue)] long ExpectedVersion
);
