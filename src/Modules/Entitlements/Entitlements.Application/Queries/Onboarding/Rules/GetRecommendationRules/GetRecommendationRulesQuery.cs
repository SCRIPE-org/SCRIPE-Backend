using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs.Onboarding;

namespace Entitlements.Application.Queries.Onboarding.Rules.GetRecommendationRules;

/// <summary>
/// Query to retrieve a paginated list of RecommendationRules for admin management.
/// </summary>
public sealed record GetRecommendationRulesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? CategoryId = null,
    bool? IsSystem = null
) : IQuery<Result<PagedResult<AdminRecommendationRuleListResponse>>>;
