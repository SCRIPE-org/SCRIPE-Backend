using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Onboarding.UpdateAnswerOption;

/// <summary>Updates an existing answer option.</summary>
public sealed record UpdateAnswerOptionCommand(
    string QuestionId,
    string OptionId,
    string Value,
    string LabelEn,
    string LabelAr,
    string? SublabelEn,
    string? SublabelAr,
    string? IconKey,
    int SignalWeight,
    int RelevanceBoost
) : ICommand, IInvalidatesCache
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["AnswerOption:"];
}
