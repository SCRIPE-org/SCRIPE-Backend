using System.ComponentModel.DataAnnotations;
using Venue.Domain.Entities;

namespace Venue.Application.DTOs;

/// <summary>Update facilityResourceProfile request DTO. FacilityId is immutable and not included.</summary>
/// <summary>
/// Represents the UpdateFacilityResourceProfileRequest type.
/// </summary>
public sealed record UpdateFacilityResourceProfileRequest(
    [Required] [MaxLength(50)] string Code,
    [Required] [MaxLength(200)] string Name,
    [MaxLength(1000)] string? Description,
    [Required] [MaxLength(50)] string ResourceKindCode,
    string? TimeZoneId,
    OperatingDays Days,
    TimeOnly? OpensAt,
    TimeOnly? ClosesAt,
    int SetupBufferMinutes,
    int CleanupBufferMinutes,
    IReadOnlyList<UsageTypeInput>? UsageTypes
)
{
    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
