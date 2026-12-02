using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Onboarding.UpdateAnswerOption;

/// <summary>Updates an existing answer option.</summary>
/// <remarks>
/// FLS write-path enforcement resource key -- "onboardingquestions", shared with
/// <c>UpdateOnboardingQuestionCommand</c> and <c>UpdateAnswerOptionConditionsCommand</c> since all
/// three write through <c>OnboardingQuestionsController</c> (lowercased controller name minus the
/// "Controller" suffix; no <c>[Resource]</c> override). Guards <c>LabelEn</c>, <c>LabelAr</c>,
/// <c>SublabelEn</c>, <c>SublabelAr</c>.
///
/// Accepted limitation: <c>SublabelEn</c>/<c>SublabelAr</c> are nullable and
/// <c>UpdateAnswerOptionCommandHandler</c> assigns them unconditionally with no <c>!= null</c>
/// guard, so a caller restricted from writing either can still send <c>null</c> to silently clear
/// it -- indistinguishable from ordinary omission. Same trade-off <c>UpdateAdminCommand</c>
/// documents for its own patch-safe fields.
/// </remarks>
/// <summary>
/// Represents the UpdateAnswerOptionCommand type.
/// </summary>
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
) : ICommand, IInvalidatesCache, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["AnswerOption:"];

    public string RestrictableResource => "onboardingquestions";
}
