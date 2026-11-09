using System.ComponentModel.DataAnnotations;

namespace Venue.Application.DTOs;

/// <summary>Request DTO for updating a venueProfile.</summary>
/// <summary>
/// Represents the UpdateVenueProfileRequest type.
/// </summary>
public sealed record UpdateVenueProfileRequest(
    [Required] [MaxLength(50)] string Code,
    [Required] [MaxLength(200)] string Name,
    [MaxLength(1000)] string? Description,
    bool? IsActive,
    bool? EnableGuestExperience = null,
    bool? ExposeCancellationToGuests = null
)
{
    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
