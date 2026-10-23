namespace Venue.Application.DTOs;

/// <summary>Response DTO for venueProfile details (GET by ID).</summary>
/// <summary>
/// Represents the VenueProfileResponse type.
/// </summary>
public sealed record VenueProfileResponse(
    string Id,
    string SiteId,
    string Code,
    string Name,
    string? Description,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    string? SiteName = null,
    bool EnableGuestExperience = false,
    bool ExposeCancellationToGuests = false,
    byte[]? RowVersion = null
);

