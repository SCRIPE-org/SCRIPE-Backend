using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Onboarding.Rules.CreateRecommendationRule;

/// <summary>
/// Command payload record used to execute state changes for create recommendation rule command.
/// Contains fields such as Name, EditionCategoryId, ConditionJson, RecommendedTierLevel.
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
) : ICommand<string>, IInvalidatesCache, IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["RecommendationRules:"];
    public string WebhookEventType => "recommendation_rule.created";
}
