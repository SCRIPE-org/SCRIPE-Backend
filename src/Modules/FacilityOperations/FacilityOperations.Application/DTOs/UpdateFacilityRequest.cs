using System.ComponentModel.DataAnnotations;

namespace FacilityOperations.Application.DTOs;

/// <summary>Update facility request DTO. VenueProfileId is immutable and not included.</summary>
public sealed record UpdateFacilityRequest(
    [Required][MaxLength(50)] string Code,
    [Required][MaxLength(200)] string Name,
    [MaxLength(1000)] string? Description
)
{
    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
