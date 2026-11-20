using System.ComponentModel.DataAnnotations;

namespace Venue.Application.DTOs;

/// <summary>
/// Request payload for creating a blackout or maintenance resource block.
/// </summary>
public sealed record CreateResourceBlockRequest(
    [Required] string ResourceId,
    [Required] string TimeZoneId,
    DateTime StartLocal,
    DateTime EndLocal,
    bool HardBlock,
    [Required] string Reason
);
