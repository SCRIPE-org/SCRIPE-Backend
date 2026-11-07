using Venue.Domain.Entities;

namespace Venue.Application.DTOs;

/// <summary>Response DTO for schedulableResource list (GET list).</summary>
/// <summary>
/// Represents the SchedulableResourceListResponse type.
/// </summary>
public sealed record SchedulableResourceListResponse(
    string Id,
    string FacilityResourceProfileId,
    string Name,
    string? Description,
    bool IsComposite,
    PublicationStatus PublicationStatus,
    DateTime CreatedAt,
    string? ImageUrl = null
);
