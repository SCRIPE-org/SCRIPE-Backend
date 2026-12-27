namespace Entitlements.Application.DTOs.Onboarding;

/// <summary>
/// User-facing list-item response DTO for an OnboardingQuestion.
/// Used in paginated list responses — does not include the full options list.
/// </summary>
public sealed record UserOnboardingQuestionListResponse(
    string Id,
    string Key,
    string? EditionCategoryId,
    string QuestionType,
    int SortOrder,
    string LabelEn,
    string LabelAr,
    bool IsRequired,
    bool IsSystem,
    bool IsActive,
    DateTime CreatedAt
);
