namespace Entitlements.Application.DTOs.Onboarding;

/// <summary>
/// Response DTO for a single onboarding question, including its localized text and answer options.
/// </summary>
public sealed record OnboardingQuestionDto(
    Guid Id,
    string Key,
    string QuestionType,
    int MinSelections,
    int MaxSelections,
    bool IsRequired,
    int SortOrder,
    string? DependsOnQuestionKey,
    string? DependsOnAnswerValue,
    string Label,
    string? Hint,
    string? IconKey,
    IReadOnlyList<OnboardingAnswerOptionDto> Options
);
