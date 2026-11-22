using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Onboarding.Rules.DeleteRecommendationRule;

/// <summary>
/// Command payload record used to execute state changes for delete recommendation rule command.
/// Contains fields such as Id, WebhookEventType.
/// </summary>
public sealed record DeleteRecommendationRuleCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["RecommendationRules:"];
    public string WebhookEventType => "recommendation_rule.deleted";
}
