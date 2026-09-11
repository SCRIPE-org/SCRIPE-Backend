using System.ComponentModel.DataAnnotations;

namespace FacilityOperations.Application.DTOs;

/// <summary>Request DTO for updating a venueProfile.</summary>
public sealed record UpdateVenueProfileRequest(
    [Required][MaxLength(50)] string Code,
    [Required][MaxLength(200)] string Name,
    [MaxLength(1000)] string? Description,
    bool? IsActive
)
{
    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
