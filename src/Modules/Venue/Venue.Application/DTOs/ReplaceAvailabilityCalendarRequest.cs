using System.ComponentModel.DataAnnotations;

namespace Venue.Application.DTOs;

/// <summary>
/// Request payload for atomically replacing an availability calendar's weekly pattern.
/// </summary>
public sealed record ReplaceAvailabilityCalendarRequest(
    [Required] string TimeZoneId,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo,
    [Required] IReadOnlyList<AvailabilityWindowInput> Windows,
    [Range(1, long.MaxValue)] long ExpectedVersion,
    byte[]? RowVersion = null
);
