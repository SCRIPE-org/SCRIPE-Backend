using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Onboarding.Questions.DeleteOnboardingQuestion;

/// <summary>
/// Command payload record used to execute state changes for delete onboarding question command.
/// Contains fields such as Id, WebhookEventType.
/// </summary>
public sealed record DeleteOnboardingQuestionCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["OnboardingQuestions:"];
    public string WebhookEventType => "onboarding_question.deleted";
}
