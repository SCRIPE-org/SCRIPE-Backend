using Entitlements.Application.Commands.TenantPlanPromotions.CreateTenantPlanPromotion;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;

namespace Entitlements.Application.Commands.TenantPlanPromotions.CreateTenantPlanPromotion;

/// <summary>Create a new promotion for a tenant's plans.</summary>
/// <summary>
/// Represents the CreateTenantPlanPromotionCommand type.
/// </summary>
public sealed record CreateTenantPlanPromotionCommand(
    string TenantId,
    string? TenantPlanId,
    string Code,
    string? Description,
    string DiscountType,
    decimal DiscountValue,
    int? MaxRedemptions,
    DateTime StartsAt,
    DateTime? ExpiresAt,
    decimal? MinimumAmount,
    string? ApplicableCycles,
    bool IsAutoApplied,
    bool IsStackable
) : ICommand<string>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["TenantPlanPromotions:"];
}
