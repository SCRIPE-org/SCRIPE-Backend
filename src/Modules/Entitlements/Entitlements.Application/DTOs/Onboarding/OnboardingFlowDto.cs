namespace Entitlements.Application.DTOs.Onboarding;

/// <summary>
/// Response DTO representing the complete onboarding question flow for a given context.
/// </summary>
public sealed record OnboardingFlowDto(
    IReadOnlyList<OnboardingQuestionDto> Questions
);
