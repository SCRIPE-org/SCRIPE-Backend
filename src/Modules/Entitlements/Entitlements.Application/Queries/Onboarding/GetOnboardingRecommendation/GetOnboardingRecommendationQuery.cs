using Entitlements.Application.DTOs.Onboarding;

namespace Entitlements.Application.Queries.Onboarding.GetOnboardingRecommendation;

/// <summary>
/// Runs the deterministic rule-driven scoring engine and returns the recommended edition.
/// </summary>
public sealed record GetOnboardingRecommendationQuery(
    Guid? CategoryId,
    IReadOnlyList<AnswerInput> Answers,
    string Lang = "en"
) : IQuery<Result<OnboardingRecommendationDto>>;

/// <summary>A single answer from the user: question key + selected option values.</summary>
/// <summary>
/// Represents the AnswerInput type.
/// </summary>
public sealed record AnswerInput(
    string QuestionKey,
    IReadOnlyList<string> SelectedValues
);
