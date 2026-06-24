using Entitlements.Application.Commands.TenantPlanPromotions.UpdateTenantPlanPromotion;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;

namespace Entitlements.Application.Commands.TenantPlanPromotions.UpdateTenantPlanPromotion;

/// <summary>Update an existing promotion.</summary>
public sealed record UpdateTenantPlanPromotionCommand(
    string Id,
    string TenantId,
    string? TenantPlanId,
    string Code,
    string? Description,
    string DiscountType,
    decimal DiscountValue,
    int? MaxRedemptions,
    DateTime StartsAt,
    DateTime? ExpiresAt,
    bool IsActive,
    decimal? MinimumAmount,
    string? ApplicableCycles,
    bool IsAutoApplied,
    bool IsStackable
) : ICommand, IInvalidatesCache
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["TenantPlanPromotions:"];
}
