namespace Entitlements.Application.DTOs.Onboarding;

/// <summary>
/// Request DTO for an answer option submitted by a user when creating or updating an OnboardingQuestion.
/// </summary>
public sealed record UserAnswerOptionRequest(
    string Value,
    string LabelEn,
    string LabelAr,
    string? SublabelEn,
    string? SublabelAr,
    string? IconKey,
    int SortOrder,
    int SignalWeight = 0
);
