using System.ComponentModel.DataAnnotations;
using Venue.Application.Commands;

namespace Venue.Application.DTOs;

/// <summary>Request DTO for defining a resource's base weekly availability calendar.</summary>
/// <summary>
/// Represents the DefineAvailabilityRequest type.
/// </summary>
public sealed record DefineAvailabilityRequest(
    [Required] string ResourceId,
    [Required] string TimeZoneId,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo,
    [Required] IReadOnlyList<AvailabilityWindowInput> Windows
);
