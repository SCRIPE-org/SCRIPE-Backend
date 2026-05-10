using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries;

/// <summary>Get paginated list of promotions for a tenant.</summary>
public sealed record GetTenantPlanPromotionsQuery(
    string TenantId, int Page = 1, int PageSize = 20, string? Search = null
) : IQuery<PagedResult<TenantPlanPromotionListResponse>>;

/// <summary>Get a specific promotion by ID.</summary>
public sealed record GetTenantPlanPromotionByIdQuery(string Id, string TenantId)
    : IQuery<TenantPlanPromotionResponse>;
