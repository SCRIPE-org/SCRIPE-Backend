using Entitlements.Application.Queries.Promotions.GetTenantPlanPromotionById;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Promotions.GetTenantPlanPromotionById;

/// <summary>Get a specific promotion by ID.</summary>
/// <summary>
/// Represents the GetTenantPlanPromotionByIdQuery type.
/// </summary>
public sealed record GetTenantPlanPromotionByIdQuery(string Id, string TenantId)
    : IQuery<Result<TenantPlanPromotionResponse>>;
