namespace Entitlements.Application.DTOs.Onboarding;

/// <summary>
/// Request DTO for an answer option submitted by an admin when creating or updating an OnboardingQuestion.
/// </summary>
public sealed record AdminAnswerOptionRequest(
    string Value,
    string LabelEn,
    string LabelAr,
    string? SublabelEn,
    string? SublabelAr,
    string? IconKey,
    int SortOrder,
    int SignalWeight = 0
);
