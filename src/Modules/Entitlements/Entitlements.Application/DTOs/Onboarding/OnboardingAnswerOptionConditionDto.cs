namespace Entitlements.Application.DTOs.Onboarding;

/// <summary>
/// Response DTO for a single option-level visibility condition on an
/// <see cref="OnboardingAnswerOptionDto"/>. Conditions are evaluated client-side;
/// the backend only returns them so the frontend can show/hide the option based on
/// the answers given to an earlier question.
/// </summary>
public sealed record OnboardingAnswerOptionConditionDto(
    /// <summary>Stable Key of the preceding question whose answer this condition reacts to.</summary>
    string DependsOnQuestionKey,
    /// <summary>The set of answer values that satisfy this condition.</summary>
    IReadOnlyList<string> MatchValues,
    /// <summary>How <c>MatchValues</c> is matched (enum name, e.g. "AnyOf").</summary>
    string MatchMode
);
