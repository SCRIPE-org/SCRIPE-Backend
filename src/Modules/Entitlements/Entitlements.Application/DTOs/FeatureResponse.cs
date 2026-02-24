namespace Entitlements.Application.DTOs;

/// <summary>
      /// Response DTO for feature details (GET by ID)
      /// </summary>
public sealed record FeatureResponse(
string Id,
string Name,
string? Description,
bool IsActive,
DateTime CreatedAt,
DateTime? ModifiedAt
);