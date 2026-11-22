using System.ComponentModel.DataAnnotations;

namespace Venue.Application.DTOs;

/// <summary>
/// Request payload for updating an existing blackout or maintenance resource block.
/// </summary>
public sealed record UpdateResourceBlockRequest(
    [Required] string TimeZoneId,
    DateTime StartLocal,
    DateTime EndLocal,
    bool HardBlock,
    [Required] string Reason,
    [Range(1, long.MaxValue)] long ExpectedVersion,
    byte[]? RowVersion = null
);
