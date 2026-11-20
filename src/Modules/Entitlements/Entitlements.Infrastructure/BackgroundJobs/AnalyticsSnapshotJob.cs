using Core.Application.Abstractions;
using Core.Infrastructure.BackgroundJobs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.BackgroundJobs;

/// <summary>
/// Nightly background job that pre-computes analytics snapshots for each tenant.
///
/// For each tenant with active/recent subscriptions, computes:
///   - MRR movement (new, expansion, contraction, churn, reactivation)
///   - Subscription counts (active, new, churned, trial, conversions)
///   - Revenue totals and ARPU
///   - Activity signals (via ITenantActivityResolver → Identity module)
///   - Platform aggregate row (TenantId = Guid.Empty)
///
/// Schedule: 3:00 AM UTC daily
///   → After reconciliation jobs (2:00 AM) so data is settled
///   → Before health score job (4:00 AM) which consumes snapshots
///
/// Each tenant is processed in isolation — a failure on one tenant
/// never blocks others.
/// </summary>
public sealed class AnalyticsSnapshotJob : IAutoRegisteredJob
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<AnalyticsSnapshotJob> _logger;

    public AnalyticsSnapshotJob(
        IServiceProvider serviceProvider,
        ILogger<AnalyticsSnapshotJob> logger
    )
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public string JobId => "entitlements-analytics-snapshot";
    public string CronExpression => "0 3 * * *"; // 3:00 AM UTC daily

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("[{JobId}] Analytics snapshot job started.", JobId);

        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
        var snapshotRepo = scope.ServiceProvider.GetRequiredService<IAnalyticsSnapshotRepository>();
        var activityResolver = scope.ServiceProvider.GetRequiredService<ITenantActivityResolver>();
        var subscriptionRepo = scope.ServiceProvider.GetRequiredService<ISubscriptionRepository>();
        var tenantInfoResolver = scope.ServiceProvider.GetService<ITenantInfoResolver>();

        var now = DateTime.UtcNow;
        var currentMonthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var previousMonthStart = currentMonthStart.AddMonths(-1);
        var tenantCount = 0;
        var errorCount = 0;

        try
        {
            var internalIds =
                tenantInfoResolver != null
                    ? (await tenantInfoResolver.GetInternalTenantIdsAsync(ct)).ToList()
                    : [];

            // ── 1. Get all distinct commercial tenant IDs with active/recent subscriptions ──
            var subQuery = db
                .TenantSubscriptions.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(s =>
                    !s.IsDeleted
                    && (s.Edition == null || s.Edition.Scope != EditionScope.Internal)
                );

            if (internalIds.Count > 0)
                subQuery = subQuery.Where(s => !internalIds.Contains(s.TenantId));

            var tenantIds = await subQuery
                .Select(s => s.TenantId)
                .Distinct()
                .ToListAsync(ct);

            _logger.LogInformation(
                "[{JobId}] Found {Count} tenants to process.",
                JobId,
                tenantIds.Count
            );

            // ── 2. Batch fetch activity signals ──
            var activities = await activityResolver.GetActivityBatchAsync(
                tenantIds,
                currentMonthStart,
                now,
                ct
            );

            // ── 3. Process each tenant ──
            var allSnapshots = new List<AnalyticsSnapshot>();

            foreach (var tenantId in tenantIds)
            {
                try
                {
                    var snapshot = await ComputeTenantSnapshotAsync(
                        db,
                        snapshotRepo,
                        tenantId,
                        currentMonthStart,
                        previousMonthStart,
                        now,
                        activities,
                        ct
                    );

                    allSnapshots.Add(snapshot);
                    tenantCount++;
                }
                catch (Exception ex)
                {
                    errorCount++;
                    _logger.LogError(
                        ex,
                        "[{JobId}] Failed to compute snapshot for tenant {TenantId}.",
                        JobId,
                        tenantId
                    );
                }
            }

            // ── 4. Compute platform aggregate ──
            try
            {
                var aggregate = ComputePlatformAggregate(
                    allSnapshots,
                    currentMonthStart,
                    snapshotRepo
                );
                allSnapshots.Add(aggregate);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[{JobId}] Failed to compute platform aggregate.", JobId);
            }

            // ── 5. Batch upsert ──
            await snapshotRepo.UpsertBatchAsync(allSnapshots, ct);
            await db.SaveChangesAsync(ct);

            _logger.LogInformation(
                "[{JobId}] Analytics snapshot job completed. Tenants={Count}, Errors={Errors}.",
                JobId,
                tenantCount,
                errorCount
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "[{JobId}] Analytics snapshot job failed with unhandled exception.",
                JobId
            );
        }
    }

    private async Task<AnalyticsSnapshot> ComputeTenantSnapshotAsync(
        EntitlementsDbContext db,
        IAnalyticsSnapshotRepository snapshotRepo,
        Guid tenantId,
        DateTime currentMonthStart,
        DateTime previousMonthStart,
        DateTime now,
        Dictionary<Guid, TenantActivityInfo> activities,
        CancellationToken ct
    )
    {
        // Get previous month's snapshot for MRR start
        var prevSnapshot = await snapshotRepo.GetLatestForTenantAsync(tenantId, ct);
        var mrrStart = prevSnapshot?.MrrEnd ?? 0m;

        // Current tenant commercial subscriptions
        var subs = await db
            .TenantSubscriptions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s =>
                !s.IsDeleted
                && s.TenantId == tenantId
                && (s.Edition == null || s.Edition.Scope != EditionScope.Internal)
            )
            .ToListAsync(ct);

        // Active subscriptions
        var activeSubs = subs.Where(s =>
                s.Status == SubscriptionStatus.Active
                && s.StartDate <= now
                && (s.EndDate == null || s.EndDate > now)
            )
            .ToList();

        // New subscriptions this month
        var newSubs = subs.Where(s => s.CreatedAt >= currentMonthStart && s.CreatedAt < now)
            .ToList();

        // Churned this month
        var churnedSubs = subs.Where(s =>
                s.Status == SubscriptionStatus.Canceled
                && s.ModifiedAt >= currentMonthStart
                && s.ModifiedAt < now
            )
            .ToList();

        // Trial subs
        var trialSubs = activeSubs.Where(s => s.Status == SubscriptionStatus.Trialing).ToList();

        // Trial conversions (was trial, now active, converted this month)
        var trialConversions = subs.Count(s =>
            s.Status == SubscriptionStatus.Active
            && s.TrialEndsAt.HasValue
            && s.TrialEndsAt.Value >= currentMonthStart
            && s.TrialEndsAt.Value < now
        );

        decimal MonthlyMrr(Entitlements.Domain.Entities.TenantSubscription s) =>
            s.Type switch
            {
                SubscriptionType.Yearly => Math.Round(s.TotalAmountUsd / 12m, 2),
                SubscriptionType.Lifetime => 0m, // Lifetime subs don't contribute to MRR
                SubscriptionType.Free => 0m, // Free subs don't contribute to MRR
                _ => s.TotalAmountUsd, // Monthly, Trial, AddOn
            };
        var mrrEnd = activeSubs.Sum(MonthlyMrr);

        // MRR movements (simplified — would need change tracking for full precision)
        var mrrNew = newSubs
            .Where(s =>
                !subs.Any(old =>
                    old.Id != s.Id
                    && old.TenantId == s.TenantId
                    && old.EditionId != s.EditionId
                    && old.Status == SubscriptionStatus.Canceled
                )
            )
            .Sum(MonthlyMrr);

        var mrrChurn = churnedSubs.Sum(MonthlyMrr);

        // Revenue from invoices
        var totalRevenue = await db
            .Invoices.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(i =>
                !i.IsDeleted
                && i.TenantId == tenantId
                && i.PaidAt >= currentMonthStart
                && i.PaidAt < now
                && i.Status == InvoiceStatus.Paid
            )
            .SumAsync(i => i.Total, ct);

        // Activity signals
        var activity = activities.GetValueOrDefault(tenantId, TenantActivityInfo.Empty);

        var arpu = activeSubs.Count > 0 ? Math.Round(mrrEnd / activeSubs.Count, 2) : 0m;

        return new AnalyticsSnapshot
        {
            TenantId = tenantId,
            Month = currentMonthStart,
            MrrStart = mrrStart,
            MrrEnd = mrrEnd,
            MrrNew = mrrNew,
            MrrExpansion = 0m, // Requires edition change tracking
            MrrContraction = 0m,
            MrrChurn = mrrChurn,
            MrrReactivation = 0m, // Requires re-subscription detection
            ActiveSubscriptions = activeSubs.Count,
            NewSubscriptions = newSubs.Count,
            ChurnedSubscriptions = churnedSubs.Count,
            TrialSubscriptions = trialSubs.Count,
            TrialConversions = trialConversions,
            TotalRevenue = totalRevenue,
            Arpu = arpu,
            Currency = "USD",
            AdminLoginCount = activity.AdminLoginCount,
            UserLoginCount = activity.UserLoginCount,
            ActiveUserCount = activity.ActiveUserCount,
            TotalUserCount = activity.TotalUserCount,
            ApiCallCount = activity.ApiCallCount,
            HealthScore = 0m, // Computed by TenantHealthScoreJob
            PreviousHealthScore = prevSnapshot?.HealthScore ?? 0m,
            AtRiskNotified = false,
        };
    }

    private AnalyticsSnapshot ComputePlatformAggregate(
        List<AnalyticsSnapshot> tenantSnapshots,
        DateTime currentMonthStart,
        IAnalyticsSnapshotRepository snapshotRepo
    )
    {
        return new AnalyticsSnapshot
        {
            TenantId = Guid.Empty, // Platform aggregate marker
            Month = currentMonthStart,
            MrrStart = tenantSnapshots.Sum(s => s.MrrStart),
            MrrEnd = tenantSnapshots.Sum(s => s.MrrEnd),
            MrrNew = tenantSnapshots.Sum(s => s.MrrNew),
            MrrExpansion = tenantSnapshots.Sum(s => s.MrrExpansion),
            MrrContraction = tenantSnapshots.Sum(s => s.MrrContraction),
            MrrChurn = tenantSnapshots.Sum(s => s.MrrChurn),
            MrrReactivation = tenantSnapshots.Sum(s => s.MrrReactivation),
            ActiveSubscriptions = tenantSnapshots.Sum(s => s.ActiveSubscriptions),
            NewSubscriptions = tenantSnapshots.Sum(s => s.NewSubscriptions),
            ChurnedSubscriptions = tenantSnapshots.Sum(s => s.ChurnedSubscriptions),
            TrialSubscriptions = tenantSnapshots.Sum(s => s.TrialSubscriptions),
            TrialConversions = tenantSnapshots.Sum(s => s.TrialConversions),
            TotalRevenue = tenantSnapshots.Sum(s => s.TotalRevenue),
            Arpu =
                tenantSnapshots.Count > 0
                    ? Math.Round(
                        tenantSnapshots.Sum(s => s.MrrEnd)
                            / Math.Max(1, tenantSnapshots.Sum(s => s.ActiveSubscriptions)),
                        2
                    )
                    : 0m,
            Currency = "USD",
            AdminLoginCount = tenantSnapshots.Sum(s => s.AdminLoginCount),
            UserLoginCount = tenantSnapshots.Sum(s => s.UserLoginCount),
            ActiveUserCount = tenantSnapshots.Sum(s => s.ActiveUserCount),
            TotalUserCount = tenantSnapshots.Sum(s => s.TotalUserCount),
            ApiCallCount = tenantSnapshots.Sum(s => s.ApiCallCount),
            HealthScore =
                tenantSnapshots.Count > 0
                    ? Math.Round(tenantSnapshots.Average(s => s.HealthScore), 2)
                    : 0m,
            PreviousHealthScore = 0m,
            AtRiskNotified = false,
        };
    }
}
