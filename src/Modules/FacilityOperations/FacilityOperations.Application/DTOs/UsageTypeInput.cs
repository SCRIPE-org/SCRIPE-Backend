using System.ComponentModel.DataAnnotations;

namespace FacilityOperations.Application.DTOs;

/// <summary>
/// One usage type entry as supplied by a caller creating/updating a resource profile.
/// Lengths match the owned FacilityResourceUsageType column sizes exactly
/// (FacilityResourceProfileConfiguration) so an oversized value fails validation with a
/// clean message instead of a raw SQL truncation error at the database boundary.
/// </summary>
public sealed record UsageTypeInput(
    [property: MaxLength(50)] string Code,
    [property: MaxLength(200)] string Label);
