namespace Venue.Application.DTOs;

/// <summary>Response DTO for venueProfile list (GET list).</summary>
/// <summary>
/// Represents the VenueProfileListResponse type.
/// </summary>
public sealed record VenueProfileListResponse(
    string Id,
    string SiteId,
    string Code,
    string Name,
    string? Description,
    bool IsActive,
    DateTime CreatedAt,
    string? SiteName = null,
    bool EnableGuestExperience = false,
    bool ExposeCancellationToGuests = false,
    byte[]? RowVersion = null
);

