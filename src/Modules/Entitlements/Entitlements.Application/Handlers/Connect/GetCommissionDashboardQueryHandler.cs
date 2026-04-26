using Core.Application.Common;
using Core.Application.Messaging;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Queries;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Handlers.Connect;

/// <summary>
/// Returns platform-wide commission dashboard stats.
/// GlobalCommissionRate is read from the DB singleton (ConnectPlatformSettings),
/// falling back to StripeSettings.DefaultCommissionRate if the singleton is missing.
/// </summary>
public sealed class GetCommissionDashboardQueryHandler
    : IQueryHandler<GetCommissionDashboardQuery, CommissionDashboardResponse>
{
    private readonly IPlatformCommissionRepository _commissionRepo;
    private readonly IStripeConnectService _connectService;
    private readonly IConnectPlatformSettingsRepository _settingsRepo;

    public GetCommissionDashboardQueryHandler(
        IPlatformCommissionRepository commissionRepo,
        IStripeConnectService connectService,
        IConnectPlatformSettingsRepository settingsRepo
    )
    {
        _commissionRepo = commissionRepo;
        _connectService = connectService;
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

        // Read live rate from DB; fall back to appsettings if singleton is missing
        var platformSettings = await _settingsRepo.GetAsync(ct);
        var globalRate = platformSettings?.GlobalCommissionRate
            ?? _connectService.GetDefaultCommissionRate();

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
