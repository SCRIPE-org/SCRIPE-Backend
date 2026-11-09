using System.ComponentModel.DataAnnotations;

namespace Venue.Application.DTOs;

/// <summary>Create facility request DTO.</summary>
/// <summary>
/// Represents the CreateFacilityRequest type.
/// </summary>
public sealed record CreateFacilityRequest(
    [Required] string VenueProfileId,
    [Required] [MaxLength(50)] string Code,
    [Required] [MaxLength(200)] string Name,
    [MaxLength(1000)] string? Description
);
