using Core.Application.Common;
using Core.Application.Messaging;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Queries;

/// <summary>
/// Query to retrieve the platform Stripe dashboard data.
/// Returns account info, balance, recent transactions, payouts, Connect summary, and quick links.
/// </summary>
public sealed record GetPlatformStripeDashboardQuery : IQuery<PlatformStripeDashboardResponse>;

/// <summary>Handler for GetPlatformStripeDashboardQuery.</summary>
public sealed class GetPlatformStripeDashboardQueryHandler
    : IQueryHandler<GetPlatformStripeDashboardQuery, PlatformStripeDashboardResponse>
{
    private readonly IStripePlatformService _stripePlatform;
    private readonly ITenantStripeAccountRepository _accountRepo;
    private readonly IPlatformCommissionRepository _commissionRepo;
    private readonly ILogger<GetPlatformStripeDashboardQueryHandler> _logger;

    public GetPlatformStripeDashboardQueryHandler(
        IStripePlatformService stripePlatform,
        ITenantStripeAccountRepository accountRepo,
        IPlatformCommissionRepository commissionRepo,
        ILogger<GetPlatformStripeDashboardQueryHandler> logger
    )
    {
        _stripePlatform = stripePlatform;
        _accountRepo = accountRepo;
        _commissionRepo = commissionRepo;
        _logger = logger;
    }

    public async Task<Result<PlatformStripeDashboardResponse>> Handle(
        GetPlatformStripeDashboardQuery request,
        CancellationToken ct
    )
    {
        try
        {
            // ── Stripe API calls (live data) — fire all in parallel ──
            var accountTask = _stripePlatform.GetAccountInfoAsync(ct);
            var balanceTask = _stripePlatform.GetBalanceAsync(ct);
            var transactionsTask = _stripePlatform.GetRecentTransactionsAsync(10, ct);
            var payoutsTask = _stripePlatform.GetRecentPayoutsAsync(5, ct);

            // ── Local DB: Connect account counts + commission stats (SQL-level) ──
            var accountCountsTask = _accountRepo.GetAccountStatusCountsAsync(ct);
            var platformStatsTask = _commissionRepo.GetPlatformStatsAsync(ct);

            await Task.WhenAll(accountTask, balanceTask, transactionsTask, payoutsTask,
                accountCountsTask, platformStatsTask);

            var (totalAccounts, activeAccounts, pendingOnboarding, disabledAccounts) = accountCountsTask.Result;
            var platformStats = platformStatsTask.Result;

            var connectSummary = new PlatformConnectSummary(
                TotalAccounts: totalAccounts,
                ActiveAccounts: activeAccounts,
                PendingOnboarding: pendingOnboarding,
                DisabledAccounts: disabledAccounts,
                TotalCommissionsEarned: platformStats.TotalCommission,
                TotalCommissionsPending: platformStats.TotalPending
            );

            var links = _stripePlatform.GetDashboardLinks();

            return new PlatformStripeDashboardResponse(
                Account: accountTask.Result,
                Balance: balanceTask.Result,
                RecentTransactions: transactionsTask.Result,
                RecentPayouts: payoutsTask.Result,
                ConnectSummary: connectSummary,
                Links: links
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve platform Stripe dashboard data");
            return Error.Problem("stripe.unavailable",
                "Unable to retrieve Stripe account data. Please check your Stripe configuration.");
        }
    }
}
