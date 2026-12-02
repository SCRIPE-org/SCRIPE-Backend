using System.ComponentModel.DataAnnotations;

namespace Venue.Application.DTOs;

/// <summary>
/// One usage type entry as supplied by a caller creating/updating a resource profile.
/// Lengths match the owned FacilityResourceUsageType column sizes exactly
/// (FacilityResourceProfileConfiguration) so an oversized value fails validation with a
/// clean message instead of a raw SQL truncation error at the database boundary.
/// </summary>
public sealed record UsageTypeInput(
    [MaxLength(50)] string Code,
    [MaxLength(200)] string Label,
    string? SportId = null
);
