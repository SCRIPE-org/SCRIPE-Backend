using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Application.DTOs;

/// <summary>Response DTO for schedulableResource list (GET list).</summary>
public sealed record SchedulableResourceListResponse(
    string Id,
    string FacilityResourceProfileId,
    string Name,
    string? Description,
    bool IsComposite,
    PublicationStatus PublicationStatus,
    DateTime CreatedAt
);
