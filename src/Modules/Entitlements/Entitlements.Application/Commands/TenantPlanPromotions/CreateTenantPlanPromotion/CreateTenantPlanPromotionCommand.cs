using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.TenantPlanPromotions.CreateTenantPlanPromotion;
using Entitlements.Application.DTOs;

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
) : ICommand<string>, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["TenantPlanPromotions:"];
}
