using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Onboarding.UpdateAnswerOptionConditions;

/// <summary>
/// Replaces all visibility conditions on an answer option.
/// Pass an empty list to remove all conditions (make the option always visible).
/// </summary>
public sealed record UpdateAnswerOptionConditionsCommand(
    string OptionId,
    IReadOnlyList<AnswerOptionConditionDto> Conditions
) : ICommand, IInvalidatesCache
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["AnswerOptionConditions:"];
}

/// <summary>
/// Defines utility methods and parameters for the Answer Option Condition Dto component within the identity, billing, or system layers.
/// </summary>
public sealed record AnswerOptionConditionDto(
    string DependsOnQuestionKey,
    IReadOnlyList<string> MatchValues,
    string MatchMode
);
