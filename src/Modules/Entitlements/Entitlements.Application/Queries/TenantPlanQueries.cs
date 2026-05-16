using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries;

// ──────────────────────────────────────────────────────────────────
// TENANT PLAN QUERIES
// ──────────────────────────────────────────────────────────────────

/// <summary>Get paginated list of plans for a tenant.</summary>
public sealed record GetTenantPlansQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    bool? IsActive = null
) : IRequest<Result<PagedResult<TenantPlanListResponse>>>;

/// <summary>Get full plan detail including feature definitions.</summary>
public sealed record GetTenantPlanByIdQuery(string Id, string TenantId)
    : IRequest<Result<TenantPlanResponse>>;

// ──────────────────────────────────────────────────────────────────
// USER SUBSCRIPTION QUERIES
// ──────────────────────────────────────────────────────────────────

/// <summary>Get paginated list of user subscriptions for a tenant (admin view).</summary>
public sealed record GetUserSubscriptionsQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Status = null,
    string? PlanId = null
) : IRequest<Result<PagedResult<UserSubscriptionListResponse>>>;

/// <summary>Get a specific user subscription by ID.</summary>
public sealed record GetUserSubscriptionByIdQuery(string Id, string TenantId)
    : IRequest<Result<UserSubscriptionResponse>>;

/// <summary>
/// Get the caller's own active subscription within the current tenant context.
/// Used by end-users to check their own access tier.
/// </summary>
public sealed record GetMyUserSubscriptionQuery(string TenantId)
    : IRequest<Result<UserSubscriptionResponse?>>;
