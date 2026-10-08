using Entitlements.Application.Commands.TenantPlanPromotions.DeleteTenantPlanPromotion;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;

namespace Entitlements.Application.Commands.TenantPlanPromotions.DeleteTenantPlanPromotion;

/// <summary>Soft-delete a promotion.</summary>
/// <summary>
/// Represents the DeleteTenantPlanPromotionCommand type.
/// </summary>
public sealed record DeleteTenantPlanPromotionCommand(string Id, string TenantId)
    : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["TenantPlanPromotions:"];
}
