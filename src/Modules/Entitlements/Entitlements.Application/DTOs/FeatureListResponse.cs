namespace Entitlements.Application.DTOs;

/// <summary>
      /// Response DTO for feature list (GET list)
      /// </summary>
public sealed record FeatureListResponse(
string Id,
string Name,
string? Description,
bool IsActive,
DateTime CreatedAt
);