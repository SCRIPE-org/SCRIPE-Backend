using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Onboarding.Rules.CreateRecommendationRule;

/// <summary>
/// Command to create a new RecommendationRule for the Intelligence Engine scoring.
/// </summary>
public sealed record CreateRecommendationRuleCommand(
    string Name,
    string? EditionCategoryId,
    string ConditionJson,
    int? RecommendedTierLevel,
    int ScoreBonus,
    string ReasonEn,
    string ReasonAr,
    int Priority
) : ICommand<string>, IInvalidatesCache, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["RecommendationRules:"];
    public string WebhookEventType => "recommendation_rule.created";
}
