namespace Entitlements.Application.DTOs.Onboarding;

/// <summary>
/// User-facing list-item response DTO for a RecommendationRule.
/// Used in paginated list responses.
/// </summary>
public sealed record UserRecommendationRuleListResponse(
    string Id,
    string Name,
    string? EditionCategoryId,
    int? RecommendedTierLevel,
    int ScoreBonus,
    int Priority,
    bool IsSystem,
    bool IsActive,
    DateTime CreatedAt
);
