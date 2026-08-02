namespace FacilityOperations.Application.DTOs;

/// <summary>Response DTO for venueProfile list (GET list).</summary>
public sealed record VenueProfileListResponse(
    string Id,
    string Code,
    string Name,
    string? Description,
    bool IsActive,
    DateTime CreatedAt
);
