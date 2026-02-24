using System.ComponentModel.DataAnnotations;

namespace Entitlements.Application.DTOs;

/// <summary>
      /// Request DTO for updating a feature
      /// </summary>
public sealed record UpdateFeatureRequest(
[Required] [MaxLength(200)] string Name,
[MaxLength(500)] string? Description,
bool? IsActive
);