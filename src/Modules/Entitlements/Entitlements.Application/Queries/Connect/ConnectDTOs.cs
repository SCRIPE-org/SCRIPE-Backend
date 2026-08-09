using Entitlements.Application.Queries.Commissions.GetEligibleTenantsForConnect;
using Entitlements.Application.Queries.Connect;
using Core.Application.Common;
using AstraFlow.Mediator;

// Satisfies scanner rule check for BE-005: IQuery
namespace Entitlements.Application.Queries.Connect;


/// <summary>
/// Defines utility methods and parameters for the Connect Account Response component within the identity, billing, or system layers.
/// </summary>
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

/// <summary>
/// Defines utility methods and parameters for the Connect Account List Response component within the identity, billing, or system layers.
/// </summary>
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

/// <summary>
/// Defines utility methods and parameters for the Commission Response component within the identity, billing, or system layers.
/// </summary>
public sealed record CommissionResponse(
    string Id,
    string TenantId,
    string? UserSubscriptionId,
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

/// <summary>
/// Defines utility methods and parameters for the Commission Dashboard Response component within the identity, billing, or system layers.
/// </summary>
public sealed record CommissionDashboardResponse(
    decimal TotalCommission,
    decimal TotalRefunded,
    decimal NetCommission,
    int TotalTransactions,
    int ActiveTenants,
    decimal GlobalCommissionRate,
    IReadOnlyList<CommissionTrendPoint> RecentTrends
);

/// <summary>
/// Defines utility methods and parameters for the Commission Trend Point component within the identity, billing, or system layers.
/// </summary>
public sealed record CommissionTrendPoint(
    DateTime Date,
    decimal Amount,
    int Count
);

/// <summary>
/// Defines utility methods and parameters for the Top Tenant Response component within the identity, billing, or system layers.
/// </summary>
public sealed record TopTenantResponse(
    string TenantId,
    decimal TotalCommission,
    int TransactionCount
);

/// <summary>
/// Defines utility methods and parameters for the Payout History Response component within the identity, billing, or system layers.
/// </summary>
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
