using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Entitlements.Application.DTOs.Onboarding;

namespace Entitlements.Application.Commands.Onboarding.Questions.UpdateOnboardingQuestion;

/// <summary>
/// Command payload record used to execute state changes for update onboarding question command.
/// Contains fields such as Id, Key, EditionCategoryId, QuestionType.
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
) : ICommand, IInvalidatesCache, IWebhookEmitter
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["OnboardingQuestions:"];
    public string WebhookEventType => "onboarding_question.updated";
}
