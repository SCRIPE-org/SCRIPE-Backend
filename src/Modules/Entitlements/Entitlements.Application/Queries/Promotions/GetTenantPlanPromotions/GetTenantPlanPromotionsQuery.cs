using Entitlements.Application.Queries.Promotions.GetTenantPlanPromotions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Promotions.GetTenantPlanPromotions;

/// <summary>Get paginated list of promotions for a tenant.</summary>
/// <summary>
/// Represents the GetTenantPlanPromotionsQuery type.
/// </summary>
public sealed record GetTenantPlanPromotionsQuery(
    string TenantId, int Page = 1, int PageSize = 20, string? Search = null
) : IQuery<Result<PagedResult<TenantPlanPromotionListResponse>>>;
