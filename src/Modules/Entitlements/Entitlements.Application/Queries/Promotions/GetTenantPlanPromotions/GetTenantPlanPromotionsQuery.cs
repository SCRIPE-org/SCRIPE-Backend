using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Promotions.GetTenantPlanPromotions;

namespace Entitlements.Application.Queries.Promotions.GetTenantPlanPromotions;

/// <summary>Get paginated list of promotions for a tenant.</summary>
/// <summary>
/// Represents the GetTenantPlanPromotionsQuery type.
/// </summary>
public sealed record GetTenantPlanPromotionsQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<Result<PagedResult<TenantPlanPromotionListResponse>>>;
