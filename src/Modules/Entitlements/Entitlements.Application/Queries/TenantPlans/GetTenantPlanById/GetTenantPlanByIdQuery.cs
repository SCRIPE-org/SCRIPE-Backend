using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.TenantPlans.GetTenantPlanById;

namespace Entitlements.Application.Queries.TenantPlans.GetTenantPlanById;

/// <summary>Get full plan detail including feature definitions.</summary>
/// <summary>
/// Represents the GetTenantPlanByIdQuery type.
/// </summary>
public sealed record GetTenantPlanByIdQuery(string Id, string TenantId)
    : IQuery<Result<TenantPlanResponse>>;
