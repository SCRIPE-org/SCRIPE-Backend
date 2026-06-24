using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Onboarding.Rules.DeleteRecommendationRule;

/// <summary>
/// Command payload record used to execute state changes for delete recommendation rule command.
/// Contains fields such as Id, WebhookEventType.
/// </summary>
public sealed record DeleteRecommendationRuleCommand(string Id)
    : ICommand, IInvalidatesCache, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["RecommendationRules:"];
    public string WebhookEventType => "recommendation_rule.deleted";
}
