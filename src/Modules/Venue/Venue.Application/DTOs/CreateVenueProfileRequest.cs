using System.ComponentModel.DataAnnotations;

namespace Venue.Application.DTOs;

/// <summary>Request DTO for creating a venueProfile.</summary>
/// <summary>
/// Represents the CreateVenueProfileRequest type.
/// </summary>
public sealed record CreateVenueProfileRequest(
    [Required] string SiteId,
    [Required] [MaxLength(50)] string Code,
    [Required] [MaxLength(200)] string Name,
    [MaxLength(1000)] string? Description,
    bool? EnableGuestExperience = null,
    bool? ExposeCancellationToGuests = null
);
