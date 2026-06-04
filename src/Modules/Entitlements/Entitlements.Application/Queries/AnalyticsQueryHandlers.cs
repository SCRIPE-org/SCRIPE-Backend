using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;

/// <summary>
/// Handler for GetRevenueAnalyticsQuery — returns analytics overview KPIs.
/// Reads from pre-computed snapshots with real-time delta merge for the current month.
/// </summary>
public sealed class GetRevenueAnalyticsQueryHandler
    : IRequestHandler<GetRevenueAnalyticsQuery, Result<AnalyticsOverviewResponse>>
{
    private readonly IAnalyticsSnapshotRepository _snapshotRepo;
    private readonly ISubscriptionRepository _subscriptionRepo;

    public GetRevenueAnalyticsQueryHandler(
        IAnalyticsSnapshotRepository snapshotRepo,
        ISubscriptionRepository subscriptionRepo)
    {
        _snapshotRepo = snapshotRepo;
        _subscriptionRepo = subscriptionRepo;
    }

    public async Task<Result<AnalyticsOverviewResponse>> Handle(
        GetRevenueAnalyticsQuery request, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var from = request.From ?? now.AddMonths(-12);
        var to = request.To ?? now;
        var tenantId = request.TenantId ?? Guid.Empty; // Guid.Empty = platform aggregate

        // ── 1. Get historical snapshots ──
        var snapshots = await _snapshotRepo.GetByTenantAsync(tenantId, from, to, ct);

        // ── 2. Get current real-time data for today's delta ──
        var currentMrr = await _subscriptionRepo.ComputeMrrAsync(ct);
        var activeCount = await _subscriptionRepo.CountActiveAsync(ct);
        var trialCount = await _subscriptionRepo.CountTrialingAsync(ct);
        var cancelledLast30 = await _subscriptionRepo.CountCancelledSinceAsync(now.AddDays(-30), ct);

        // ── 3. Compute KPIs ──
        var latestSnapshot = snapshots.Count > 0 ? snapshots[^1] : null;
        var previousSnapshot = snapshots.Count > 1 ? snapshots[^2] : null;

        var previousMrr = previousSnapshot?.MrrEnd ?? 0m;
        var mrrGrowth = previousMrr > 0
            ? Math.Round((currentMrr - previousMrr) / previousMrr * 100, 2)
            : 0m;

        var totalRevenuePeriod = snapshots.Sum(s => s.TotalRevenue);
        var newSubsPeriod = snapshots.Sum(s => s.NewSubscriptions);
        var churnedSubsPeriod = snapshots.Sum(s => s.ChurnedSubscriptions);

        var churnRate = activeCount + cancelledLast30 > 0
            ? Math.Round((decimal)cancelledLast30 / (activeCount + cancelledLast30) * 100, 2)
            : 0m;

        var arpu = activeCount > 0
            ? Math.Round(currentMrr / activeCount, 2)
            : 0m;

        // Trial conversion rate: last 3 months
        var last3Months = snapshots.TakeLast(3).ToList();
        var totalTrials = last3Months.Sum(s => s.TrialSubscriptions + s.TrialConversions);
        var totalConversions = last3Months.Sum(s => s.TrialConversions);
        var trialConversionRate = totalTrials > 0
            ? Math.Round((decimal)totalConversions / totalTrials * 100, 2)
            : 0m;

        // ── 4. Build trend data ──
        var mrrTrend = snapshots.Select(s => new MonthlyMrrPoint(
            s.Month, s.MrrEnd, s.TotalRevenue, s.ActiveSubscriptions
        )).ToList();

        // Add current month as real-time data point
        var currentMonthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        if (!mrrTrend.Any(t => t.Month == currentMonthStart))
        {
            mrrTrend.Add(new MonthlyMrrPoint(currentMonthStart, currentMrr, 0m, activeCount));
        }

        var netRevenueDelta = currentMrr - previousMrr;

        return Result.Success<AnalyticsOverviewResponse>(new AnalyticsOverviewResponse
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
        });
    }
}

/// <summary>
/// Handler for GetMrrMovementQuery — MRR waterfall by month.
/// </summary>
public sealed class GetMrrMovementQueryHandler
    : IRequestHandler<GetMrrMovementQuery, Result<MrrMovementResponse>>
{
    private readonly IAnalyticsSnapshotRepository _snapshotRepo;

    public GetMrrMovementQueryHandler(IAnalyticsSnapshotRepository snapshotRepo)
    {
        _snapshotRepo = snapshotRepo;
    }

    public async Task<Result<MrrMovementResponse>> Handle(
        GetMrrMovementQuery request, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var from = request.From ?? now.AddMonths(-12);
        var to = request.To ?? now;
        var tenantId = request.TenantId ?? Guid.Empty;

        var snapshots = await _snapshotRepo.GetByTenantAsync(tenantId, from, to, ct);

        var movements = snapshots.Select(s => new MrrMovementPoint(
            s.Month,
            s.MrrStart,
            s.MrrEnd,
            s.MrrNew,
            s.MrrExpansion,
            s.MrrContraction,
            s.MrrChurn,
            s.MrrReactivation,
            s.MrrEnd - s.MrrStart
        )).ToList();

        return Result.Success<MrrMovementResponse>(new MrrMovementResponse
        {
            Movements = movements,
            TotalNewMrr = snapshots.Sum(s => s.MrrNew),
            TotalExpansionMrr = snapshots.Sum(s => s.MrrExpansion),
            TotalContractionMrr = snapshots.Sum(s => s.MrrContraction),
            TotalChurnMrr = snapshots.Sum(s => s.MrrChurn),
            TotalReactivationMrr = snapshots.Sum(s => s.MrrReactivation),
            NetMrrChange = snapshots.Sum(s => s.MrrEnd - s.MrrStart),
            Currency = "USD",
        });
    }
}

/// <summary>
/// Handler for GetCohortAnalysisQuery — tenant retention cohort matrix.
/// Groups tenants by their signup month (first snapshot with ActiveSubscriptions > 0)
/// and tracks retention over subsequent months.
/// </summary>
public sealed class GetCohortAnalysisQueryHandler
    : IRequestHandler<GetCohortAnalysisQuery, Result<CohortAnalysisResponse>>
{
    private readonly IAnalyticsSnapshotRepository _snapshotRepo;

    public GetCohortAnalysisQueryHandler(IAnalyticsSnapshotRepository snapshotRepo)
    {
        _snapshotRepo = snapshotRepo;
    }

    public async Task<Result<CohortAnalysisResponse>> Handle(
        GetCohortAnalysisQuery request, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var cohortStart = request.CohortStart ?? now.AddMonths(-12);
        var cohortEnd = request.CohortEnd ?? now;

        var allSnapshots = await _snapshotRepo.GetCohortDataAsync(cohortStart, cohortEnd, ct);

        // Group snapshots by tenant, find each tenant's first active month (cohort month)
        var tenantGroups = allSnapshots
            .GroupBy(s => s.TenantId)
            .Where(g => g.Any(s => s.ActiveSubscriptions > 0))
            .ToList();

        // Build cohort map: cohortMonth → list of tenant IDs
        var cohortMap = new Dictionary<DateTime, List<Guid>>();
        foreach (var group in tenantGroups)
        {
            var firstActive = group.OrderBy(s => s.Month)
                .FirstOrDefault(s => s.ActiveSubscriptions > 0);
            if (firstActive == null) continue;

            var cohortMonth = firstActive.Month;
            if (!cohortMap.ContainsKey(cohortMonth))
                cohortMap[cohortMonth] = new List<Guid>();
            cohortMap[cohortMonth].Add(group.Key);
        }

        // Build retention matrix
        var cohortRows = new List<CohortRow>();
        var maxMonths = 0;

        foreach (var (cohortMonth, tenantIds) in cohortMap.OrderBy(kv => kv.Key))
        {
            var initialCount = tenantIds.Count;
            var cells = new List<CohortCell>();

            var monthsFromCohort = (int)((cohortEnd - cohortMonth).TotalDays / 30);
            maxMonths = Math.Max(maxMonths, monthsFromCohort);

            for (var i = 0; i <= monthsFromCohort; i++)
            {
                var targetMonth = cohortMonth.AddMonths(i);
                var activeInMonth = allSnapshots.Count(s =>
                    tenantIds.Contains(s.TenantId) &&
                    s.Month == targetMonth &&
                    s.ActiveSubscriptions > 0);

                var retention = initialCount > 0
                    ? Math.Round((decimal)activeInMonth / initialCount * 100, 1)
                    : 0m;

                cells.Add(new CohortCell(i, activeInMonth, retention));
            }

            cohortRows.Add(new CohortRow(cohortMonth, initialCount, cells));
        }

        return Result.Success<CohortAnalysisResponse>(new CohortAnalysisResponse
        {
            Cohorts = cohortRows,
            MaxMonthsTracked = maxMonths,
        });
    }
}

/// <summary>
/// Handler for GetLtvByEditionQuery — LTV prediction per edition.
/// LTV = Average Monthly Revenue × Average Lifetime (months).
/// Requires minimum 3 months data and 10 subscriptions per edition.
/// </summary>
public sealed class GetLtvByEditionQueryHandler
    : IRequestHandler<GetLtvByEditionQuery, Result<LtvAnalysisResponse>>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IEditionRepository _editionRepo;

    public GetLtvByEditionQueryHandler(
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo)
    {
        _subscriptionRepo = subscriptionRepo;
        _editionRepo = editionRepo;
    }

    public async Task<Result<LtvAnalysisResponse>> Handle(
        GetLtvByEditionQuery request, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var allSubs = await _subscriptionRepo.GetAllSubscriptionsAsync(ct);

        // Filter to specific tenant if requested
        var subs = request.TenantId.HasValue
            ? allSubs.Where(s => s.TenantId == request.TenantId.Value).ToList()
            : allSubs.ToList();

        // Group by edition
        var editionGroups = subs.GroupBy(s => s.EditionId).ToList();
        var (editions, _) = await _editionRepo.GetPagedAsync(1, 1000, ct: ct);
        var editionMap = editions.ToDictionary(e => e.Id, e => e.Name);

        var editionLtvs = new List<EditionLtv>();

        foreach (var group in editionGroups)
        {
            var editionId = group.Key;
            var editionName = editionMap.GetValueOrDefault(editionId, "Unknown");
            var subsList = group.ToList();

            // Minimum threshold check
            var minMonths = 3;
            var minSubs = 10;
            var hasEnoughData = subsList.Count >= minSubs;

            if (!hasEnoughData)
            {
                editionLtvs.Add(new EditionLtv(
                    editionId, editionName, 0, 0, 0, subsList.Count, true));
                continue;
            }

            // Calculate average lifetime (months)
            var lifetimes = subsList.Select(s =>
            {
                var end = s.EndDate ?? now;
                return Math.Max(1, (end - s.StartDate).TotalDays / 30.0);
            }).ToList();

            var avgLifetime = (decimal)lifetimes.Average();
            var hasMinDuration = avgLifetime >= minMonths;

            if (!hasMinDuration)
            {
                editionLtvs.Add(new EditionLtv(
                    editionId, editionName, 0, 0, 0, subsList.Count, true));
                continue;
            }

            // Calculate average monthly revenue (using TotalAmountUsd for normalization)
            var avgMonthlyRevenue = subsList.Average(s =>
            {
                var months = Math.Max(1, (decimal)((s.EndDate ?? now) - s.StartDate).TotalDays / 30m);
                return s.TotalAmountUsd / months;
            });

            var avgLtv = Math.Round(avgMonthlyRevenue * avgLifetime, 2);

            editionLtvs.Add(new EditionLtv(
                editionId,
                editionName,
                avgLtv,
                Math.Round(avgMonthlyRevenue, 2),
                Math.Round(avgLifetime, 1),
                subsList.Count,
                false
            ));
        }

        return Result.Success<LtvAnalysisResponse>(new LtvAnalysisResponse
        {
            Editions = editionLtvs.OrderByDescending(e => e.AverageLtv).ToList(),
        });
    }
}
