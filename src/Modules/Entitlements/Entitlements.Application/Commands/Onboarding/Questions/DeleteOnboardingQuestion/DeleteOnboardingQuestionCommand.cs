using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Onboarding.Questions.DeleteOnboardingQuestion;

/// <summary>
/// Command to soft-delete an OnboardingQuestion.
/// System-seeded questions are protected from deletion.
/// </summary>
public sealed record DeleteOnboardingQuestionCommand(string Id)
    : ICommand, IInvalidatesCache, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["OnboardingQuestions:"];
    public string WebhookEventType => "onboarding_question.deleted";
}
