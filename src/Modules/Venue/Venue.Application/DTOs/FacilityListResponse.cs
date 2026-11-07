namespace Venue.Application.DTOs;

/// <summary>Facility list response DTO (used in paginated lists).</summary>
/// <summary>
/// Represents the FacilityListResponse type.
/// </summary>
public sealed record FacilityListResponse(
    string Id,
    string VenueProfileId,
    string Code,
    string Name,
    string? Description,
    DateTime CreatedAt,
    string? VenueProfileName = null,
    byte[]? RowVersion = null
);

