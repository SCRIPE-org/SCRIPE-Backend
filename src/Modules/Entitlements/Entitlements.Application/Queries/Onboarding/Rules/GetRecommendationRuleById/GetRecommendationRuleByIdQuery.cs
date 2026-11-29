using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Entitlements.Application.DTOs.Onboarding;

namespace Entitlements.Application.Queries.Onboarding.Rules.GetRecommendationRuleById;

/// <summary>
/// Query to retrieve full details of a single RecommendationRule by encrypted ID.
/// </summary>
public sealed record GetRecommendationRuleByIdQuery(string Id)
    : IQuery<Result<AdminRecommendationRuleResponse>>,
        ICacheable
{
    public string CacheKey => $"RecommendationRules:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
