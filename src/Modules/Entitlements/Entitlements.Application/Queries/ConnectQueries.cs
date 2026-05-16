using Core.Application.Common;
using AstraFlow.Mediator;

namespace Entitlements.Application.Queries;

// ──────────────────────────────────────────────────────────────────
// STRIPE CONNECT QUERIES
// ──────────────────────────────────────────────────────────────────

/// <summary>Get a tenant's Stripe Connect account status.</summary>
public sealed record GetConnectAccountQuery(string TenantId)
    : IRequest<Result<ConnectAccountResponse>>;

/// <summary>Get paginated list of all Connect accounts (platform admin).</summary>
public sealed record GetConnectAccountsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Status = null
) : IRequest<Result<PagedResult<ConnectAccountListResponse>>>;

/// <summary>Get the Stripe Express dashboard URL for a tenant.</summary>
public sealed record GetConnectDashboardLinkQuery(string TenantId)
    : IRequest<Result<string>>;

/// <summary>Get paginated commissions for a specific tenant.</summary>
public sealed record GetTenantCommissionsQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Status = null,
    DateTime? FromDate = null,
    DateTime? ToDate = null
) : IRequest<Result<PagedResult<CommissionResponse>>>;

/// <summary>Get paginated commissions across all tenants (platform dashboard).</summary>
public sealed record GetAllCommissionsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Status = null,
    DateTime? FromDate = null,
    DateTime? ToDate = null
) : IRequest<Result<PagedResult<CommissionResponse>>>;

/// <summary>Get platform-wide commission dashboard stats.</summary>
public sealed record GetCommissionDashboardQuery()
    : IRequest<Result<CommissionDashboardResponse>>;

/// <summary>Get commission trends for charting (daily aggregates).</summary>
public sealed record GetCommissionTrendsQuery(
    int Days = 30,
    string? TenantId = null
) : IRequest<Result<IReadOnlyList<CommissionTrendPoint>>>;

/// <summary>Get top revenue-generating tenants.</summary>
public sealed record GetTopTenantsQuery(
    int Top = 10,
    DateTime? FromDate = null
) : IRequest<Result<IReadOnlyList<TopTenantResponse>>>;

/// <summary>Get payout history for a specific tenant.</summary>
public sealed record GetTenantPayoutsQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20
) : IRequest<Result<PayoutHistoryResponse>>;

/// <summary>
/// Get the current tenant's own transactions (JWT-scoped, no admin required).
/// Includes payments received, refunds, and financial summary.
/// Industry-standard merchant dashboard data.
/// </summary>
public sealed record GetMyTransactionsQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Status = null,
    string? Type = null,
    DateTime? FromDate = null,
    DateTime? ToDate = null
) : IRequest<Result<TenantTransactionsResponse>>;

/// <summary>
/// Get tenants eligible for Stripe Connect onboarding (excludes the System/root tenant).
/// Used by the platform admin UI to populate the tenant picker when creating a Connect account.
/// </summary>
public sealed record GetEligibleTenantsForConnectQuery(
    string? Search = null
) : IRequest<Result<IReadOnlyList<EligibleTenantItem>>>;

// ──────────────────────────────────────────────────────────────────
// RESPONSE DTOs
// ──────────────────────────────────────────────────────────────────

public sealed record ConnectAccountResponse(
    string Id,
    string TenantId,
    string TenantName,
    string StripeAccountId,
    string AccountType,
    string OnboardingStatus,
    bool ChargesEnabled,
    bool PayoutsEnabled,
    DateTime? OnboardingCompletedAt,
    string? DisabledReason,
    string? DefaultCurrency,
    string? Country,
    decimal? CommissionRate,
    int PayoutDelayDays,
    DateTime? LastPayoutAt,
    decimal TotalPayoutsAmount,
    int TotalPayoutsCount,
    bool IsFullyOnboarded,
    decimal EffectiveCommissionRate
);

public sealed record ConnectAccountListResponse(
    string Id,
    string TenantId,
    string TenantName,
    string StripeAccountId,
    string OnboardingStatus,
    bool ChargesEnabled,
    bool PayoutsEnabled,
    string? Country,
    decimal EffectiveCommissionRate,
    decimal TotalPayoutsAmount,
    DateTime CreatedAt
);

public sealed record CommissionResponse(
    string Id,
    string TenantId,
    string UserSubscriptionId,
    string StripePaymentIntentId,
    decimal GrossAmount,
    decimal CommissionAmount,
    decimal CommissionRate,
    decimal NetAmount,
    string Currency,
    string Status,
    DateTime? CollectedAt,
    DateTime? RefundedAt,
    decimal? RefundedAmount,
    DateTime CreatedAt
);

public sealed record CommissionDashboardResponse(
    decimal TotalCommission,
    decimal TotalRefunded,
    decimal NetCommission,
    int TotalTransactions,
    int ActiveTenants,
    decimal GlobalCommissionRate,
    IReadOnlyList<CommissionTrendPoint> RecentTrends
);

public sealed record CommissionTrendPoint(
    DateTime Date,
    decimal Amount,
    int Count
);

public sealed record TopTenantResponse(
    string TenantId,
    decimal TotalCommission,
    int TransactionCount
);

public sealed record PayoutHistoryResponse(
    string TenantId,
    decimal TotalPayoutsAmount,
    int TotalPayoutsCount,
    DateTime? LastPayoutAt,
    IReadOnlyList<CommissionResponse> RecentCommissions
);

/// <summary>
/// Lightweight tenant item returned by GetEligibleTenantsForConnectQuery.
/// Contains only what the frontend picker needs — id (encrypted), name, code.
/// </summary>
public sealed record EligibleTenantItem(
    string Id,
    string Name,
    string Code
);

// ──────────────────────────────────────────────────────────────────
// TENANT SELF-SERVICE RESPONSE DTOs
// ──────────────────────────────────────────────────────────────────

/// <summary>
/// Full transactions response for tenant self-service.
/// Includes financial summary + paginated transaction list.
/// </summary>
public sealed record TenantTransactionsResponse(
    TenantFinancialSummary Summary,
    PagedResult<TenantTransactionItem> Transactions
);

/// <summary>
/// Financial summary for the tenant's merchant account.
/// Matches industry-standard merchant dashboard KPIs.
/// </summary>
public sealed record TenantFinancialSummary(
    decimal TotalGrossRevenue,
    decimal TotalPlatformFees,
    decimal TotalNetRevenue,
    decimal TotalRefunded,
    int TotalTransactions,
    int RefundCount,
    string Currency
);

/// <summary>
/// Single transaction item for the tenant's transaction history.
/// Covers: Payment, Refund, PartialRefund lifecycle.
/// </summary>
public sealed record TenantTransactionItem(
    string Id,
    string Type,
    string Status,
    decimal GrossAmount,
    decimal PlatformFee,
    decimal NetAmount,
    string Currency,
    decimal CommissionRate,
    string? StripePaymentIntentId,
    decimal? RefundedAmount,
    DateTime? RefundedAt,
    DateTime TransactionDate
);
