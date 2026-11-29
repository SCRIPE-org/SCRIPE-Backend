using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Promotions.GetTenantPlanPromotionById;

namespace Entitlements.Application.Queries.Promotions.GetTenantPlanPromotionById;

/// <summary>Get a specific promotion by ID.</summary>
/// <summary>
/// Represents the GetTenantPlanPromotionByIdQuery type.
/// </summary>
public sealed record GetTenantPlanPromotionByIdQuery(string Id, string TenantId)
    : IQuery<Result<TenantPlanPromotionResponse>>;
