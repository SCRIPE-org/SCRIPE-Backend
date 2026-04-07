using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Messaging;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries;

// ═══════════════════════════════════════════════════════════════
// Invoice Queries
// ═══════════════════════════════════════════════════════════════

/// <summary>Get paginated invoices for a tenant.</summary>
public sealed record GetInvoicesQuery(
    string? TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Status = null,
    string? Scope = null
) : IQuery<PagedResult<InvoiceListResponse>>;

/// <summary>Get invoice details by ID.</summary>
public sealed record GetInvoiceByIdQuery(string Id) : IQuery<InvoiceResponse>;

// ═══════════════════════════════════════════════════════════════
// Tenant Plan Queries
// ═══════════════════════════════════════════════════════════════

/// <summary>Get all plans for a tenant.</summary>
public sealed record GetTenantPlansQuery(
    string TenantId,
    bool IncludeInactive = false
) : IQuery<List<TenantPlanListResponse>>;

/// <summary>Get plan details with features.</summary>
public sealed record GetTenantPlanByIdQuery(string Id) : IQuery<TenantPlanResponse>, ICacheable
{
    public string CacheKey => $"TenantPlans:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(5);
}

/// <summary>Get publicly available plans for end-users (tenant storefront).</summary>
public sealed record GetPublicPlansQuery(string TenantId)
    : IQuery<List<TenantPlanListResponse>>;

// ═══════════════════════════════════════════════════════════════
// User Subscription Queries
// ═══════════════════════════════════════════════════════════════

/// <summary>Get all user subscriptions for a tenant.</summary>
public sealed record GetUserSubscriptionsQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Status = null,
    string? UserId = null
) : IQuery<PagedResult<UserSubscriptionListResponse>>;

/// <summary>Get a user's active subscription.</summary>
public sealed record GetUserActiveSubscriptionQuery(
    string TenantId,
    string UserId
) : IQuery<UserSubscriptionResponse?>;

// ═══════════════════════════════════════════════════════════════
// Payment Configuration Queries
// ═══════════════════════════════════════════════════════════════

/// <summary>Get tenant payment configuration.</summary>
public sealed record GetTenantPaymentConfigQuery(string TenantId)
    : IQuery<TenantPaymentConfigResponse?>;

// ═══════════════════════════════════════════════════════════════
// Revenue Analytics Queries
// ═══════════════════════════════════════════════════════════════

/// <summary>Get platform revenue summary.</summary>
public sealed record GetRevenueSummaryQuery(
    DateTime? From = null,
    DateTime? To = null
) : IQuery<RevenueSummaryResponse>;

// ═══════════════════════════════════════════════════════════════
// Module Feature Definition Queries
// ═══════════════════════════════════════════════════════════════

/// <summary>Get all registered module features.</summary>
public sealed record GetModuleFeatureDefinitionsQuery(
    string? ModuleName = null
) : IQuery<List<ModuleFeatureDefinitionResponse>>;

// ═══════════════════════════════════════════════════════════════
// Usage Dashboard Queries (Gap 2.13)
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Tenant admin dashboard: plan distribution, usage vs quota, top users, churn risk.
/// </summary>
public sealed record GetTenantUsageDashboardQuery(
    string TenantId,
    int Days = 30
) : IQuery<TenantUsageDashboardResponse>;
