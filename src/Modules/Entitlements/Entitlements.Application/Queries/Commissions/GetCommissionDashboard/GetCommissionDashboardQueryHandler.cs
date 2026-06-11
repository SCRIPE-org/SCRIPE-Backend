using Entitlements.Application.Queries.Commissions.GetCommissionDashboard;
using Entitlements.Application.Queries.Connect;
using Core.Application.Common;
using AstraFlow.Mediator;

using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Commissions.GetCommissionDashboard;

/// <summary>
/// Returns platform-wide commission dashboard stats.
/// GlobalCommissionRate is read from the DB singleton (ConnectPlatformSettings),
/// with a hardcoded 10% fallback if the singleton is missing.
/// </summary>
public sealed class GetCommissionDashboardQueryHandler
    : IRequestHandler<GetCommissionDashboardQuery, Result<CommissionDashboardResponse>>
{
    private readonly IPlatformCommissionRepository _commissionRepo;
    private readonly IConnectPlatformSettingsRepository _settingsRepo;

    public GetCommissionDashboardQueryHandler(
        IPlatformCommissionRepository commissionRepo,
        IConnectPlatformSettingsRepository settingsRepo
    )
    {
        _commissionRepo = commissionRepo;
        _settingsRepo = settingsRepo;
    }

    public async Task<Result<CommissionDashboardResponse>> Handle(
        GetCommissionDashboardQuery request,
        CancellationToken ct
    )
    {
        var (totalCommission, totalRefunded, _, totalCount, activeTenants) =
            await _commissionRepo.GetPlatformStatsAsync(ct);

        var trends = await _commissionRepo.GetDailyTrendsAsync(30, null, ct);

        var trendPoints = trends
            .Select(t => new CommissionTrendPoint(t.Date, t.Amount, t.Count))
            .ToList();

        // Read live rate from DB singleton — single source of truth
        var platformSettings = await _settingsRepo.GetAsync(ct);
        var globalRate = platformSettings?.GlobalCommissionRate ?? 0.10m;

        return new CommissionDashboardResponse(
            TotalCommission: totalCommission,
            TotalRefunded: totalRefunded,
            NetCommission: totalCommission - totalRefunded,
            TotalTransactions: totalCount,
            ActiveTenants: activeTenants,
            GlobalCommissionRate: globalRate,
            RecentTrends: trendPoints
        );
    }
}
