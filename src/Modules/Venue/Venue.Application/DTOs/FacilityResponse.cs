namespace Venue.Application.DTOs;

/// <summary>Facility detail response DTO.</summary>
/// <summary>
/// Represents the FacilityResponse type.
/// </summary>
public sealed record FacilityResponse(
    string Id,
    string VenueProfileId,
    string Code,
    string Name,
    string? Description,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    string? VenueProfileName = null,
    byte[]? RowVersion = null
);

