using System.ComponentModel.DataAnnotations;
using ResourceSchedulingBooking.Application.Commands;

namespace ResourceSchedulingBooking.Application.DTOs;

public sealed record ReplaceAvailabilityCalendarRequest(
    [Required] string TimeZoneId,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo,
    [Required] IReadOnlyList<AvailabilityWindowInput> Windows,
    [Range(1, long.MaxValue)] long ExpectedVersion);
