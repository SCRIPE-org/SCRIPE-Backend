using System.ComponentModel.DataAnnotations;
using Venue.Domain.Entities;

namespace Venue.Application.DTOs;

/// <summary>Request DTO for creating a dated availability exception for a resource.</summary>
/// <summary>
/// Represents the CreateAvailabilityExceptionRequest type.
/// </summary>
public sealed record CreateAvailabilityExceptionRequest(
    [Required] string ResourceId,
    [Required] string TimeZoneId,
    DateTime StartLocal,
    DateTime EndLocal,
    AvailabilityExceptionMode Mode,
    [Required] string Reason,
    int Priority
);
