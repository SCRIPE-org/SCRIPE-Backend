
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.DTOs;

/// <summary>
/// Complete response for the Platform Stripe Dashboard page.
/// Aggregates account info, balance, recent transactions, payouts, Connect summary, and quick links.
/// </summary>
public sealed record PlatformStripeDashboardResponse(
    PlatformAccountInfo Account,
    PlatformBalanceInfo Balance,
    List<PlatformBalanceTransaction> RecentTransactions,
    List<PlatformPayout> RecentPayouts,
    PlatformConnectSummary ConnectSummary,
    PlatformStripeLinks Links
);

/// <summary>
/// Aggregated stats about Stripe Connect accounts and commissions.
/// Computed from local DB — not from the Stripe API.
/// </summary>
public sealed record PlatformConnectSummary(
    int TotalAccounts,
    int ActiveAccounts,
    int PendingOnboarding,
    int DisabledAccounts,
    decimal TotalCommissionsEarned,
    decimal TotalCommissionsPending
);
