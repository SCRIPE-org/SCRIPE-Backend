namespace Entitlements.Application.DTOs.Onboarding;

/// <summary>
/// Admin-facing response DTO for an OnboardingAnswerOption.
/// Returned as part of the AdminOnboardingQuestionResponse.
/// </summary>
public sealed record AdminAnswerOptionResponse(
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
