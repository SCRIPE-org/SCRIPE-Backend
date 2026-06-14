namespace Entitlements.Application.DTOs.Onboarding;

/// <summary>
/// Result of the rule-driven onboarding recommendation engine.
/// </summary>
public sealed record OnboardingRecommendationDto(
    /// <summary>AES-encrypted edition ID (matches PublicEditionDto.Id).</summary>
    string RecommendedEditionId,
    string RecommendedEditionName,
    int RecommendedTierLevel,
    int Score,
    IReadOnlyList<RecommendationReasonDto> Reasons,
    /// <summary>True when no rules matched and we fell back to the highest-tier edition.</summary>
    bool IsFallback
);
