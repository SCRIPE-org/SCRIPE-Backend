using System.ComponentModel.DataAnnotations;

namespace Entitlements.Application.DTOs;

/// <summary>Request DTO for creating an edition.</summary>
public sealed record CreateEditionRequest(
    [Required] [MaxLength(200)] string Name,
    [MaxLength(300)] string? DisplayNameEn,
    [MaxLength(300)] string? DisplayNameAr,
    [MaxLength(1000)] string? Description,
    string? FallbackEditionId,
    List<SetEditionFeatureRequest>? Features
);

/// <summary>Request DTO for updating an edition.</summary>
public sealed record UpdateEditionRequest(
    [Required] [MaxLength(200)] string Name,
    [MaxLength(300)] string? DisplayNameEn,
    [MaxLength(300)] string? DisplayNameAr,
    [MaxLength(1000)] string? Description,
    string? FallbackEditionId,
    string? OverflowPolicy
);

/// <summary>Request DTO for setting a feature value on an edition.</summary>
public sealed record SetEditionFeatureRequest(
    [Required] string FeatureId,
    [Required] [MaxLength(500)] string Value
);
