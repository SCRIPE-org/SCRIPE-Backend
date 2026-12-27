namespace Entitlements.Application.DTOs.Onboarding;

/// <summary>
/// User-facing full-detail response DTO for a RecommendationRule.
/// </summary>
public sealed record UserRecommendationRuleResponse(
    string Id,
    string Name,
    string? EditionCategoryId,
    string ConditionJson,
    int? RecommendedTierLevel,
    int ScoreBonus,
    string ReasonEn,
    string ReasonAr,
    int Priority,
    bool IsSystem,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);
