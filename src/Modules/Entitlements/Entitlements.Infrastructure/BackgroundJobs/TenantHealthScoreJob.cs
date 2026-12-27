using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Domain.Events;
using Core.Infrastructure.BackgroundJobs;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.BackgroundJobs;

/// <summary>
/// Nightly job that computes composite health scores for each tenant.
///
/// Health Score formula (0–100):
///   Payment Score (40%):  On-time payment rate + MRR trend
///   Activity Score (30%): Login frequency + active user ratio
///   Growth Score (30%):   Subscription growth + MRR expansion
///
/// Risk levels:
///   80–100: Healthy (green)
///   40–79:  Moderate (yellow)
///   0–39:   At-Risk (red) → triggers notification if score dropped below 40
///
/// Schedule: 4:00 AM UTC daily — after AnalyticsSnapshotJob (3:00 AM)
/// so fresh snapshot data is available.
/// </summary>
public sealed class TenantHealthScoreJob : IAutoRegisteredJob
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<TenantHealthScoreJob> _logger;

    public TenantHealthScoreJob(
        IServiceProvider serviceProvider,
        ILogger<TenantHealthScoreJob> logger
    )
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public string JobId => "entitlements-tenant-health-score";
    public string CronExpression => "0 4 * * *"; // 4:00 AM UTC daily

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("[{JobId}] Tenant health score job started.", JobId);

        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
        var snapshotRepo = scope.ServiceProvider.GetRequiredService<IAnalyticsSnapshotRepository>();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        var tenantInfoResolver = scope.ServiceProvider.GetService<ITenantInfoResolver>();

        var now = DateTime.UtcNow;
        var currentMonthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var updatedCount = 0;
        var atRiskCount = 0;
        var errorCount = 0;

        try
        {
            var internalIds =
                tenantInfoResolver != null
                    ? await tenantInfoResolver.GetInternalTenantIdsAsync(ct)
                    : new HashSet<Guid>();

            // Get all tracked commercial customer tenants
            var tenantIds = (await snapshotRepo.GetTrackedTenantIdsAsync(ct))
                .Where(id => !internalIds.Contains(id))
                .ToList();

            _logger.LogInformation(
                "[{JobId}] Computing health scores for {Count} tenants.",
                JobId,
                tenantIds.Count
            );

            foreach (var tenantId in tenantIds)
            {
                try
                {
                    // Get the latest snapshot (written by AnalyticsSnapshotJob at 3 AM)
                    var snapshot = await db
                        .AnalyticsSnapshots.IgnoreQueryFilters()
                        .FirstOrDefaultAsync(
                            s => s.TenantId == tenantId && s.Month == currentMonthStart,
                            ct
                        );

                    if (snapshot == null)
                        continue;

                    // Get previous month snapshot for trend comparison
                    var prevMonth = currentMonthStart.AddMonths(-1);
                    var prevSnapshot = await db
                        .AnalyticsSnapshots.IgnoreQueryFilters()
                        .AsNoTracking()
                        .FirstOrDefaultAsync(
                            s => s.TenantId == tenantId && s.Month == prevMonth,
                            ct
                        );

                    // ── Payment Score (40%) ──
                    var paymentScore = ComputePaymentScore(snapshot, prevSnapshot);

                    // ── Activity Score (30%) ──
                    var activityScore = ComputeActivityScore(snapshot);

                    // ── Growth Score (30%) ──
                    var growthScore = ComputeGrowthScore(snapshot, prevSnapshot);

                    // Composite score
                    var healthScore = Math.Round(
                        paymentScore * 0.40m + activityScore * 0.30m + growthScore * 0.30m,
                        2
                    );

                    healthScore = Math.Clamp(healthScore, 0m, 100m);

                    // Update snapshot (tracked entity)
                    snapshot.PreviousHealthScore = prevSnapshot?.HealthScore ?? 0m;
                    snapshot.HealthScore = healthScore;

                    // At-risk detection: score dropped below 40 and notification not yet sent
                    if (
                        healthScore < 40m
                        && !snapshot.AtRiskNotified
                        && (prevSnapshot == null || prevSnapshot.HealthScore >= 40m)
                    )
                    {
                        snapshot.AtRiskNotified = true;
                        atRiskCount++;

                        // Dispatch domain event for notification
                        try
                        {
                            await mediator.Publish(
                                new TenantAtRiskEvent(
                                    tenantId,
                                    healthScore,
                                    snapshot.PreviousHealthScore
                                ),
                                ct
                            );
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(
                                ex,
                                "[{JobId}] Failed to send at-risk notification for tenant {TenantId}.",
                                JobId,
                                tenantId
                            );
                        }
                    }

                    updatedCount++;
                }
                catch (Exception ex)
                {
                    errorCount++;
                    _logger.LogError(
                        ex,
                        "[{JobId}] Failed to compute health score for tenant {TenantId}.",
                        JobId,
                        tenantId
                    );
                }
            }

            await db.SaveChangesAsync(ct);

            _logger.LogInformation(
                "[{JobId}] Health score job completed. Updated={Updated}, AtRisk={AtRisk}, Errors={Errors}.",
                JobId,
                updatedCount,
                atRiskCount,
                errorCount
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "[{JobId}] Health score job failed with unhandled exception.",
                JobId
            );
        }
    }

    /// <summary>
    /// Payment Score (0–100): On-time payment + MRR trend.
    /// Full score if MRR is stable or growing and no churn.
    /// </summary>
    private static decimal ComputePaymentScore(
        Entitlements.Domain.Entities.AnalyticsSnapshot current,
        Entitlements.Domain.Entities.AnalyticsSnapshot? previous
    )
    {
        var score = 100m;

        // Churn penalty: -30 per churned subscription (capped)
        score -= Math.Min(60m, current.ChurnedSubscriptions * 30m);

        // MRR trend: bonus for growth, penalty for decline
        if (previous != null && previous.MrrEnd > 0)
        {
            var mrrChange = (current.MrrEnd - previous.MrrEnd) / previous.MrrEnd * 100;
            if (mrrChange < -10)
                score -= 20m; // Declining >10%
            else if (mrrChange < 0)
                score -= 10m; // Slight decline
            else if (mrrChange > 5)
                score += 10m; // Growing >5%
        }

        // No active subscriptions = critical
        if (current.ActiveSubscriptions == 0)
            score = 0m;

        return Math.Clamp(score, 0m, 100m);
    }

    /// <summary>
    /// Activity Score (0–100): Login frequency + active user engagement ratio.
    /// </summary>
    private static decimal ComputeActivityScore(
        Entitlements.Domain.Entities.AnalyticsSnapshot current
    )
    {
        var score = 50m; // Baseline

        // Operational login bonus (at least 1 login = +20)
        if (current.UserLoginCount > 0)
            score += 20m;
        if (current.UserLoginCount > 5)
            score += 10m;

        // Active login IDs relative to registered customer accounts
        if (current.TotalUserCount > 0)
        {
            var activeRatio = (decimal)current.ActiveUserCount / current.TotalUserCount;
            score += activeRatio * 30m; // Up to +30 for 100% active
        }

        // API usage signal
        if (current.ApiCallCount > 10)
            score += 5m;
        if (current.ApiCallCount > 100)
            score += 5m;

        // Zero activity = low score
        if (current.UserLoginCount == 0 && current.CustomerAccountLoginCount == 0)
            score = 10m;

        return Math.Clamp(score, 0m, 100m);
    }

    /// <summary>
    /// Growth Score (0–100): Subscription count growth + MRR expansion.
    /// </summary>
    private static decimal ComputeGrowthScore(
        Entitlements.Domain.Entities.AnalyticsSnapshot current,
        Entitlements.Domain.Entities.AnalyticsSnapshot? previous
    )
    {
        var score = 50m; // Baseline

        // New subscriptions bonus
        if (current.NewSubscriptions > 0)
            score += 20m;
        if (current.NewSubscriptions > 3)
            score += 10m;

        // MRR expansion
        if (current.MrrExpansion > 0)
            score += 15m;

        // Trial conversions
        if (current.TrialConversions > 0)
            score += 10m;

        // Net sub growth (new - churned)
        var netGrowth = current.NewSubscriptions - current.ChurnedSubscriptions;
        if (netGrowth < 0)
            score -= 20m;
        else if (netGrowth > 0)
            score += 10m;

        // Contraction penalty
        if (current.MrrContraction > 0)
            score -= 15m;

        return Math.Clamp(score, 0m, 100m);
    }
}

/// <summary>
/// Domain event raised when a tenant's health score drops below 40 (At-Risk threshold).
/// Handled by notification system to alert platform users via SignalR and Email.
/// </summary>
public record TenantAtRiskEvent(Guid TenantId, decimal CurrentScore, decimal PreviousScore)
    : INotification;
