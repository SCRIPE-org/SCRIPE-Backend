namespace Venue.Application.DTOs;

/// <summary>
/// Detailed DTO for a single blackout or maintenance resource block.
/// </summary>
public sealed record ResourceBlockResponse(
    string Id,
    string ResourceId,
    DateTime StartUtc,
    DateTime EndUtc,
    string TimeZoneId,
    bool HardBlock,
    string Reason,
    long Version,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    byte[]? RowVersion = null
);
