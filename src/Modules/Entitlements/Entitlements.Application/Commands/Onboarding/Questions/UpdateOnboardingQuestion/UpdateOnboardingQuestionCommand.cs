using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Entitlements.Application.DTOs.Onboarding;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Onboarding.Questions.UpdateOnboardingQuestion;

/// <summary>
/// Command payload record used to execute state changes for update onboarding question command.
/// Contains fields such as Id, Key, EditionCategoryId, QuestionType.
/// </summary>
/// <remarks>
/// FLS write-path enforcement resource key -- "onboardingquestions", shared with
/// <c>UpdateAnswerOptionCommand</c> and <c>UpdateAnswerOptionConditionsCommand</c> (all three write
/// through <c>OnboardingQuestionsController</c>; lowercased controller name minus "Controller",
/// no <c>[Resource]</c> override). Guards <c>LabelEn</c>, <c>LabelAr</c>, <c>HintEn</c>,
/// <c>HintAr</c>.
///
/// Accepted limitation (1): <c>HintEn</c>/<c>HintAr</c> are nullable and
/// <c>UpdateOnboardingQuestionCommandHandler</c> assigns them unconditionally with no
/// <c>!= null</c> guard, so a caller restricted from writing either can still send <c>null</c> to
/// silently clear it -- indistinguishable from ordinary omission. Same trade-off
/// <c>UpdateAdminCommand</c> documents for its own patch-safe fields.
///
/// Accepted limitation (2): <c>Options</c> is a nested child collection the handler rewrites by
/// value-matching (each option's own <c>LabelEn</c>/<c>LabelAr</c>/<c>SublabelEn</c>/
/// <c>SublabelAr</c>) -- a separate, unprotected write sub-surface this top-level per-property
/// marker cannot reach, since none of it is exposed as a named property on this command. Same
/// class of gap as <c>FacilityResourceProfile</c>'s <c>UsageTypes</c> caveat in the FLS write-path
/// Tier 2 rollout plan. Not fixed here; recorded as a known limitation.
/// </remarks>
/// <summary>
/// Represents the UpdateOnboardingQuestionCommand type.
/// </summary>
public sealed record UpdateOnboardingQuestionCommand(
    string Id,
    string Key,
    string? EditionCategoryId,
    string QuestionType,
    int MinSelections,
    int MaxSelections,
    bool IsRequired,
    int SortOrder,
    string? DependsOnQuestionKey,
    string? DependsOnAnswerValue,
    string LabelEn,
    string LabelAr,
    string? HintEn,
    string? HintAr,
    string? IconKey,
    IReadOnlyList<AdminAnswerOptionRequest> Options
) : ICommand, IInvalidatesCache, IWebhookEmitter, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["OnboardingQuestions:"];
    public string WebhookEventType => "onboarding_question.updated";

    public string RestrictableResource => "onboardingquestions";
}
