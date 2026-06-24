using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Onboarding.Rules.UpdateRecommendationRule;

/// <summary>
/// Command to update an existing RecommendationRule.
/// </summary>
public sealed record UpdateRecommendationRuleCommand(
    string Id,
    string Name,
    string? EditionCategoryId,
    string ConditionJson,
    int? RecommendedTierLevel,
    int ScoreBonus,
    string ReasonEn,
    string ReasonAr,
    int Priority
) : ICommand, IInvalidatesCache, IWebhookEmitter
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["RecommendationRules:"];
    public string WebhookEventType => "recommendation_rule.updated";
}
