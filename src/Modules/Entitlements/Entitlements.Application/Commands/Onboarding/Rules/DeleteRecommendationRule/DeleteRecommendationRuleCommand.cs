using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Onboarding.Rules.DeleteRecommendationRule;

/// <summary>
/// Command to soft-delete a RecommendationRule.
/// System-seeded rules are protected from deletion.
/// </summary>
public sealed record DeleteRecommendationRuleCommand(string Id)
    : ICommand, IInvalidatesCache, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["RecommendationRules:"];
    public string WebhookEventType => "recommendation_rule.deleted";
}
