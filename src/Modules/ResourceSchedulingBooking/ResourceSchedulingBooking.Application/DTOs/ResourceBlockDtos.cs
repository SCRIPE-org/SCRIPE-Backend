using System.ComponentModel.DataAnnotations;

namespace ResourceSchedulingBooking.Application.DTOs;

public sealed record CreateResourceBlockRequest(
    [Required] string ResourceId,
    [Required] string TimeZoneId,
    DateTime StartLocal,
    DateTime EndLocal,
    bool HardBlock,
    [Required] string Reason);

public sealed record UpdateResourceBlockRequest(
    [Required] string TimeZoneId,
    DateTime StartLocal,
    DateTime EndLocal,
    bool HardBlock,
    [Required] string Reason,
    [Range(1, long.MaxValue)] long ExpectedVersion);

public sealed record ResourceBlockListResponse(
    string Id,
    string ResourceId,
    DateTime StartUtc,
    DateTime EndUtc,
    string TimeZoneId,
    bool HardBlock,
    string Reason,
    DateTime CreatedAt,
    long Version);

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
    DateTime? ModifiedAt);
