namespace Venue.Application.DTOs;

/// <summary>
/// Summary DTO for paginated resource block listings (blackouts and maintenance blocks).
/// </summary>
public sealed record ResourceBlockListResponse(
    string Id,
    string ResourceId,
    DateTime StartUtc,
    DateTime EndUtc,
    string TimeZoneId,
    bool HardBlock,
    string Reason,
    DateTime CreatedAt,
    long Version,
    byte[]? RowVersion = null
);
