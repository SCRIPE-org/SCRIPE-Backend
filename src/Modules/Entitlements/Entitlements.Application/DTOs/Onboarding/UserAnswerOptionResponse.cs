namespace Entitlements.Application.DTOs.Onboarding;

/// <summary>
/// User-facing response DTO for an OnboardingAnswerOption.
/// Returned as part of the UserOnboardingQuestionResponse.
/// </summary>
public sealed record UserAnswerOptionResponse(
    string Id,
    string Value,
    string LabelEn,
    string LabelAr,
    string? SublabelEn,
    string? SublabelAr,
    string? IconKey,
    int SortOrder,
    int SignalWeight,
    bool IsActive
);
