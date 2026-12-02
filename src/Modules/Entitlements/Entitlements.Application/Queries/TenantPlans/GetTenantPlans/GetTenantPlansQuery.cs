using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.TenantPlans.GetTenantPlans;

namespace Entitlements.Application.Queries.TenantPlans.GetTenantPlans;

/// <summary>Get paginated list of plans for a tenant.</summary>
/// <summary>
/// Represents the GetTenantPlansQuery type.
/// </summary>
public sealed record GetTenantPlansQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    bool? IsActive = null
) : IQuery<Result<PagedResult<TenantPlanListResponse>>>;
