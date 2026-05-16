using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;

namespace Entitlements.Application.Commands;

// ──────────────────────────────────────────────────────────────────
// TENANT PLAN PROMOTION COMMANDS
// ──────────────────────────────────────────────────────────────────

/// <summary>Create a new promotion for a tenant's plans.</summary>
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
) : IRequest<Result<string>>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["TenantPlanPromotions:"];
}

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
) : IRequest<Result>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["TenantPlanPromotions:"];
}

/// <summary>Soft-delete a promotion.</summary>
public sealed record DeleteTenantPlanPromotionCommand(string Id, string TenantId)
    : IRequest<Result>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["TenantPlanPromotions:"];
}

/// <summary>Validate a promotion code (rate-limited endpoint for end-users).</summary>
public sealed record ValidateTenantPromotionCodeCommand(
    string TenantId,
    string Code,
    string? TenantPlanId
) : IRequest<Result<TenantPlanPromotionResponse>>;
