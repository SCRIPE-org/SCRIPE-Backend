using Venue.Domain.Entities;

namespace Venue.Application.DTOs;

/// <summary>Response DTO for availabilityException list (GET list).</summary>
public sealed record AvailabilityExceptionListResponse(
    string Id,
    string ResourceId,
    DateTime StartUtc,
    DateTime EndUtc,
    AvailabilityExceptionMode Mode,
    int Priority,
    DateTime CreatedAt
);
