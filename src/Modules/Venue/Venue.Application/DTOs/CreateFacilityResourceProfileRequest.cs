using System.ComponentModel.DataAnnotations;
using Venue.Domain.Entities;

namespace Venue.Application.DTOs;

/// <summary>Create facilityResourceProfile request DTO. Operating-policy fields are optional.</summary>
/// <summary>
/// Represents the CreateFacilityResourceProfileRequest type.
/// </summary>
public sealed record CreateFacilityResourceProfileRequest(
    [Required] string FacilityId,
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
);
