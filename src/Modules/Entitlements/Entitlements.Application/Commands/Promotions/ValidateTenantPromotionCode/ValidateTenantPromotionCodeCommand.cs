using Entitlements.Application.Commands.Promotions.ValidateTenantPromotionCode;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Promotions.ValidateTenantPromotionCode;

/// <summary>Validate a promotion code (rate-limited endpoint for end-users).</summary>
/// <summary>
/// Represents the ValidateTenantPromotionCodeCommand type.
/// </summary>
public sealed record ValidateTenantPromotionCodeCommand(
    string TenantId,
    string Code,
    string? TenantPlanId
) : ICommand<TenantPlanPromotionResponse>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
