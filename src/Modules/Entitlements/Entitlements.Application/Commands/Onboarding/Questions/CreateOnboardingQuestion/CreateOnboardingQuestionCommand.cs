using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Entitlements.Application.DTOs.Onboarding;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Onboarding.Questions.CreateOnboardingQuestion;

/// <summary>
/// Command payload record used to execute state changes for create onboarding question command.
/// Contains fields such as Key, EditionCategoryId, QuestionType, MinSelections.
/// </summary>
public sealed record CreateOnboardingQuestionCommand(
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
) : ICommand<string>, IInvalidatesCache, IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["OnboardingQuestions:"];
    public string WebhookEventType => "onboarding_question.created";
}
