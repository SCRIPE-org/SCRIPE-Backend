using System.ComponentModel.DataAnnotations;

namespace Entitlements.Application.DTOs;

/// <summary>
      /// Request DTO for creating a feature
      /// </summary>
public sealed record CreateFeatureRequest(
[Required] [MaxLength(200)] string Name,
[MaxLength(500)] string? Description
);