using System.ComponentModel.DataAnnotations;
using ResourceSchedulingBooking.Application.Commands;

namespace ResourceSchedulingBooking.Application.DTOs;

/// <summary>Request DTO for defining a resource's base weekly availability calendar.</summary>
public sealed record DefineAvailabilityRequest(
    [Required] string ResourceId,
    [Required] string TimeZoneId,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo,
    [Required] IReadOnlyList<AvailabilityWindowInput> Windows
);
