using Entitlements.Application.Queries.TenantPlans.GetTenantPlanById;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.TenantPlans.GetTenantPlanById;

/// <summary>Get full plan detail including feature definitions.</summary>
/// <summary>
/// Represents the GetTenantPlanByIdQuery type.
/// </summary>
public sealed record GetTenantPlanByIdQuery(string Id, string TenantId)
    : IQuery<Result<TenantPlanResponse>>;
