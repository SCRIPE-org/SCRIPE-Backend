using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Onboarding.UpdateAnswerOptionConditions;

/// <summary>
/// Replaces all visibility conditions on an answer option.
/// Pass an empty list to remove all conditions (make the option always visible).
/// </summary>
/// <remarks>
/// Full-replace surface (<c>option.Conditions.Clear()</c> then rebuilt wholesale from the
/// request's <see cref="AnswerOptionConditionDto"/> list) -- conditions are keyed by
/// <c>DependsOnQuestionKey</c>/match values, not by a per-property name, so no individual
/// property maps to "a condition" and the precise <see cref="IHasRestrictableFields"/>
/// per-property check cannot apply here. Implements <see cref="IBlanketRestrictedWrite"/>
/// instead -- the same class of full-replace-with-omission-clears risk as
/// <c>SetEditionPricesCommand</c>'s delete-then-reinsert shape. The resource key is
/// "onboardingquestions" -- shared with <c>UpdateAnswerOptionCommand</c> and
/// <c>UpdateOnboardingQuestionCommand</c>, since all three write through
/// <c>OnboardingQuestionsController</c> (lowercased controller name minus the "Controller"
/// suffix, no <c>[Resource]</c> override). No restrictable-field candidates have been identified
/// on this condition shape itself (onboarding-flow branching config, not PII/financial) -- wired
/// anyway for the shared resource's consistency across the controller's write surface.
/// </remarks>
/// <summary>
/// Represents the UpdateAnswerOptionConditionsCommand type.
/// </summary>
public sealed record UpdateAnswerOptionConditionsCommand(
    string OptionId,
    IReadOnlyList<AnswerOptionConditionDto> Conditions
) : ICommand, IInvalidatesCache, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["AnswerOptionConditions:"];

    /// <summary>See the command's own remarks for why this is blanket rather than per-property.</summary>
    public string RestrictableResource => "onboardingquestions";
}

/// <summary>
/// Defines utility methods and parameters for the Answer Option Condition Dto component within the identity, billing, or system layers.
/// </summary>
public sealed record AnswerOptionConditionDto(
    string DependsOnQuestionKey,
    IReadOnlyList<string> MatchValues,
    string MatchMode
);
