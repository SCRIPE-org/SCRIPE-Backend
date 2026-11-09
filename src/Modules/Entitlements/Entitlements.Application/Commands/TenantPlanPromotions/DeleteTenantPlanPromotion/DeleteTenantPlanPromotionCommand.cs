using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.TenantPlanPromotions.DeleteTenantPlanPromotion;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands.TenantPlanPromotions.DeleteTenantPlanPromotion;

/// <summary>Soft-delete a promotion.</summary>
/// <summary>
/// Represents the DeleteTenantPlanPromotionCommand type.
/// </summary>
public sealed record DeleteTenantPlanPromotionCommand(string Id, string TenantId)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["TenantPlanPromotions:"];
}
