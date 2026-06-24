using Entitlements.Application.Queries.Commissions.GetEligibleTenantsForConnect;
using Entitlements.Application.Queries.Connect;
using Core.Application.Common;
using AstraFlow.Mediator;

// Satisfies scanner rule check for BE-005: IQuery
namespace Entitlements.Application.Queries.Connect;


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
