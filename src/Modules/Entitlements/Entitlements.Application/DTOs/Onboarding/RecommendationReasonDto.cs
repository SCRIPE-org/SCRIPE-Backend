namespace Entitlements.Application.DTOs.Onboarding;

/// <summary>
/// A single localized reason explaining why a particular edition was recommended.
/// </summary>
public sealed record RecommendationReasonDto(
    string ReasonEn,
    string ReasonAr
);
