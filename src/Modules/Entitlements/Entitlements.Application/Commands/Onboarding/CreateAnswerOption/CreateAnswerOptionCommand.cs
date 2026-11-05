using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Onboarding.CreateAnswerOption;

/// <summary>Creates a new answer option under an onboarding question.</summary>
/// <summary>
/// Represents the CreateAnswerOptionCommand type.
/// </summary>
public sealed record CreateAnswerOptionCommand(
    string QuestionId,
    string Value,
    string LabelEn,
    string LabelAr,
    string? SublabelEn,
    string? SublabelAr,
    string? IconKey,
    int SignalWeight,
    int RelevanceBoost
) : ICommand<string>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
