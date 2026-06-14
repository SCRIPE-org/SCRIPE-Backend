namespace Entitlements.Application.DTOs.Onboarding;

/// <summary>
/// Admin-facing full-detail response DTO for an OnboardingQuestion.
/// Includes all fields and the full list of answer options.
/// </summary>
public sealed record AdminOnboardingQuestionResponse(
    string Id,
    string Key,
    string? EditionCategoryId,
    string QuestionType,
    int MinSelections,
    int MaxSelections,
    bool IsRequired,
    int SortOrder,
    string? DependsOnQuestionKey,
    string? DependsOnAnswerValue,
    string LabelEn,
    string LabelAr,
    string? HintEn,
    string? HintAr,
    string? IconKey,
    bool IsSystem,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    IReadOnlyList<AdminAnswerOptionResponse> Options
);
