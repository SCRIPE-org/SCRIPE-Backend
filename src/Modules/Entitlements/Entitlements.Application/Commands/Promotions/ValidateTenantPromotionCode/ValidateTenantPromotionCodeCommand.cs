using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.Promotions.ValidateTenantPromotionCode;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands.Promotions.ValidateTenantPromotionCode;

/// <summary>Validate a promotion code (rate-limited endpoint for end-users).</summary>
/// <summary>
/// Represents the ValidateTenantPromotionCodeCommand type.
/// </summary>
public sealed record ValidateTenantPromotionCodeCommand(
    string? TenantId,
    string Code,
    string? TenantPlanId,
    string? TenantCode = null
) : ICommand<TenantPlanPromotionResponse>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
