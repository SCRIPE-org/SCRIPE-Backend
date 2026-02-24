using System.ComponentModel.DataAnnotations;

namespace Entitlements.Application.DTOs;

/// <summary>
/// Request DTO for creating a feature
/// </summary>
public sealed record CreateFeatureRequest(
    [Required] [MaxLength(200)] string Name,
    [Required] string ValueType,
    [Required] [MaxLength(500)] string DefaultValue,
    [Required] [MaxLength(100)] string Module,
    [MaxLength(500)] string? Description
);
