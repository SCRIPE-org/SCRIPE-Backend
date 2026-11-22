using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Analytics.GetRevenueAnalytics;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Analytics.GetRevenueAnalytics;

/// <summary>
/// Handler for GetRevenueAnalyticsQuery — returns analytics overview KPIs.
/// Reads from pre-computed snapshots with real-time delta merge for the current month.
/// </summary>
public sealed class GetRevenueAnalyticsQueryHandler
    : IRequestHandler<GetRevenueAnalyticsQuery, Result<AnalyticsOverviewResponse>>
{
    private readonly IAnalyticsSnapshotRepository _snapshotRepo;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IPermissionChecker _permissionChecker;

    public GetRevenueAnalyticsQueryHandler(
        IAnalyticsSnapshotRepository snapshotRepo,
        ISubscriptionRepository subscriptionRepo,
        IPermissionChecker permissionChecker
    )
    {
        _snapshotRepo = snapshotRepo;
        _subscriptionRepo = subscriptionRepo;
        _permissionChecker = permissionChecker;
    }

    public async Task<Result<AnalyticsOverviewResponse>> Handle(
        GetRevenueAnalyticsQuery request,
        CancellationToken ct
    )
    {
        // Ownership gate. request.TenantId null means "platform-wide" — only a platform admin
        // (no tenant of their own) may request that; a specific tenantId must be one the
        // caller can access. See SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-2.
        if (request.TenantId.HasValue)
        {
            if (!await _permissionChecker.CanAccessTenantAsync(request.TenantId.Value, ct))
                return Result.Failure<AnalyticsOverviewResponse>(
                    Error.NotFound("Tenant not found.")
                );
        }
        else if (_permissionChecker.GetCurrentTenantId().HasValue)
        {
            return Result.Failure<AnalyticsOverviewResponse>(
                Error.Forbidden(
                    "Analytics.PlatformWideForbidden",
                    "Platform-wide analytics require platform admin access."
                )
            );
        }

        var now = DateTime.UtcNow;
        var from = request.From ?? now.AddMonths(-12);
        var to = request.To ?? now;
        var tenantId = request.TenantId ?? Guid.Empty; // Guid.Empty = platform aggregate (snapshot repo's own convention)

        // ── 1. Get historical snapshots ──
        var snapshots = await _snapshotRepo.GetByTenantAsync(tenantId, from, to, ct);

        // ── 2. Get current real-time data for today's delta — scoped to the same tenant as
        // the snapshots above (request.TenantId; null = platform-wide, only reachable by a
        // platform admin per the gate above). Previously always platform-wide regardless of
        // what was requested — see NEW-P0-2 defect (a). ──
        var currentMrr = await _subscriptionRepo.ComputeMrrAsync(request.TenantId, ct);
        var activeCount = await _subscriptionRepo.CountActiveAsync(request.TenantId, ct);
        var trialCount = await _subscriptionRepo.CountTrialingAsync(request.TenantId, ct);
        var cancelledLast30 = await _subscriptionRepo.CountCancelledSinceAsync(
            now.AddDays(-30),
            request.TenantId,
            ct
        );

        // ── 3. Compute KPIs ──
        var latestSnapshot = snapshots.Count > 0 ? snapshots[^1] : null;
        var previousSnapshot = snapshots.Count > 1 ? snapshots[^2] : null;

        var previousMrr = previousSnapshot?.MrrEnd ?? 0m;
        var mrrGrowth =
            previousMrr > 0 ? Math.Round((currentMrr - previousMrr) / previousMrr * 100, 2) : 0m;

        var totalRevenuePeriod = snapshots.Sum(s => s.TotalRevenue);
        var newSubsPeriod = snapshots.Sum(s => s.NewSubscriptions);
        var churnedSubsPeriod = snapshots.Sum(s => s.ChurnedSubscriptions);

        var churnRate =
            activeCount + cancelledLast30 > 0
                ? Math.Round((decimal)cancelledLast30 / (activeCount + cancelledLast30) * 100, 2)
                : 0m;

        var arpu = activeCount > 0 ? Math.Round(currentMrr / activeCount, 2) : 0m;

        // Trial conversion rate: last 3 months
        var last3Months = snapshots.TakeLast(3).ToList();
        var totalTrials = last3Months.Sum(s => s.TrialSubscriptions + s.TrialConversions);
        var totalConversions = last3Months.Sum(s => s.TrialConversions);
        var trialConversionRate =
            totalTrials > 0 ? Math.Round((decimal)totalConversions / totalTrials * 100, 2) : 0m;

        // ── 4. Build trend data ──
        var mrrTrend = snapshots
            .Select(s => new MonthlyMrrPoint(
                s.Month,
                s.MrrEnd,
                s.TotalRevenue,
                s.ActiveSubscriptions
            ))
            .ToList();

        // Add current month as real-time data point
        var currentMonthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        if (!mrrTrend.Any(t => t.Month == currentMonthStart))
        {
            mrrTrend.Add(new MonthlyMrrPoint(currentMonthStart, currentMrr, 0m, activeCount));
        }

        var netRevenueDelta = currentMrr - previousMrr;

        return Result.Success<AnalyticsOverviewResponse>(
            new AnalyticsOverviewResponse
            {
                CurrentMrr = currentMrr,
                CurrentArr = Math.Round(currentMrr * 12m, 2),
                Arpu = arpu,
                ActiveSubscriptions = activeCount,
                TrialSubscriptions = trialCount,
                TrialConversionRate = trialConversionRate,
                ChurnRate = churnRate,
                NetRevenueDelta = netRevenueDelta,
                NetRevenueDeltaPercent = mrrGrowth,
                Currency = "USD",
                PreviousMrr = previousMrr,
                MrrGrowthPercent = mrrGrowth,
                NewSubscriptionsThisPeriod = newSubsPeriod,
                ChurnedSubscriptionsThisPeriod = churnedSubsPeriod,
                TotalRevenueThisPeriod = totalRevenuePeriod,
                MrrTrend = mrrTrend,
            }
        );
    }
}
