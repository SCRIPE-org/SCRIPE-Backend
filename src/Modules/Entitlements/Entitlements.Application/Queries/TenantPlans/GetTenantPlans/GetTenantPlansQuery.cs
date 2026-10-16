using Entitlements.Application.Queries.TenantPlans.GetTenantPlans;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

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
