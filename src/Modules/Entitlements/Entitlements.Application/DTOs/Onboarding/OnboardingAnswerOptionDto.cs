namespace Entitlements.Application.DTOs.Onboarding;

/// <summary>
/// Response DTO for a single selectable answer option in the onboarding flow.
/// Labels are localized to the requested language.
/// </summary>
public sealed record OnboardingAnswerOptionDto(
    Guid Id,
    string Value,
    string Label,
    string? Sublabel,
    string? IconKey,
    int SortOrder,
    int RelevanceBoost,
    IReadOnlyList<OnboardingAnswerOptionConditionDto> Conditions
);
