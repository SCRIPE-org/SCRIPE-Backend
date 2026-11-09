using System.ComponentModel.DataAnnotations;

namespace Venue.Application.DTOs;

/// <summary>
/// Represents the CreateResourceBlockRequest type.
/// </summary>
public sealed record CreateResourceBlockRequest(
    [Required] string ResourceId,
    [Required] string TimeZoneId,
    DateTime StartLocal,
    DateTime EndLocal,
    bool HardBlock,
    [Required] string Reason
);

/// <summary>
/// Represents the UpdateResourceBlockRequest type.
/// </summary>
public sealed record UpdateResourceBlockRequest(
    [Required] string TimeZoneId,
    DateTime StartLocal,
    DateTime EndLocal,
    bool HardBlock,
    [Required] string Reason,
    [Range(1, long.MaxValue)] long ExpectedVersion,
    byte[] RowVersion = default!
);

/// <summary>
/// Represents the ResourceBlockListResponse type.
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
    long Version
);

/// <summary>
/// Represents the ResourceBlockResponse type.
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
    DateTime? ModifiedAt
);
