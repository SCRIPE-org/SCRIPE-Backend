using Core.Application.Events;
using Core.Domain.Abstractions;
using Core.Domain.Events;
using Core.Infrastructure.BackgroundJobs;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.BackgroundJobs;

/// <summary>
/// Daily background job that handles trial subscription lifecycle:
///
///   1. Finds subscriptions with Status == Trialing and TrialEndsAt &lt; now
///   2. If GracePeriodEndsAt is set and &gt; now → transitions to GracePeriod (keeps active)
///   3. If GracePeriodEndsAt &lt;= now or not set → transitions to Expired
///   4. Invalidates feature cache for affected tenants
///
/// Schedule: runs daily at 2:00 AM UTC
/// </summary>
public sealed class SubscriptionReconciliationJob : IAutoRegisteredJob
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<SubscriptionReconciliationJob> _logger;

    public SubscriptionReconciliationJob(
        IServiceProvider serviceProvider,
        ILogger<SubscriptionReconciliationJob> logger
    )
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public string JobId => "entitlements-subscription-reconciliation";
    public string CronExpression => "0 2 * * *"; // 2:00 AM daily

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("Trial reconciliation job started");

        var now = DateTime.UtcNow;
        var expired = 0;
        var graceStarted = 0;

        try
        {
            using var scope = _serviceProvider.CreateScope();
            var subscriptionRepo =
                scope.ServiceProvider.GetRequiredService<ISubscriptionRepository>();
            var featureCache = scope.ServiceProvider.GetRequiredService<IFeatureCache>();
            var publisher = scope.ServiceProvider.GetRequiredService<IPublisher>();

            // Find all trialing subscriptions that have passed their trial end date
            var trialingSubscriptions = await subscriptionRepo.GetExpiredSubscriptionsAsync(
                now,
                ct
            );

            foreach (var sub in trialingSubscriptions)
            {
                if (sub.GracePeriodEndsAt.HasValue && sub.GracePeriodEndsAt.Value > now)
                {
                    // Trial ended but grace period still active — mark as grace period
                    // The subscription remains active; features still available during grace
                    graceStarted++;
                    _logger.LogDebug(
                        "Subscription {SubId} for tenant {TenantId}: trial ended, grace period until {GraceEnd}",
                        sub.Id,
                        sub.TenantId,
                        sub.GracePeriodEndsAt
                    );
                }
                else
                {
                    // Trial and grace period both expired → expire the subscription
                    sub.Status = SubscriptionStatus.Expired;
                    sub.EndDate = now;
                    expired++;

                    // Invalidate feature cache — tenant loses edition features
                    featureCache.InvalidateTenant(sub.TenantId);

                    // Publish so other modules (Identity) can react (e.g., suspend tenant)
                    await publisher.Publish(
                        new DomainEventNotification<SubscriptionExpiredEvent>(
                            new SubscriptionExpiredEvent(
                                TenantId: sub.TenantId,
                                EditionId: sub.EditionId,
                                EditionName: sub.Edition?.Name,
                                ExpiredAt: now
                            )
                        ),
                        ct
                    );

                    _logger.LogInformation(
                        "Subscription {SubId} for tenant {TenantId}: expired (trial/subscription + grace ended)",
                        sub.Id,
                        sub.TenantId
                    );
                }
            }

            // Also check for expired grace periods on subscriptions still active
            var graceExpired = await subscriptionRepo.GetExpiredGracePeriodsAsync(now, ct);
            foreach (var sub in graceExpired)
            {
                sub.Status = SubscriptionStatus.Expired;
                sub.EndDate = now;
                expired++;

                featureCache.InvalidateTenant(sub.TenantId);

                await publisher.Publish(
                    new DomainEventNotification<SubscriptionExpiredEvent>(
                        new SubscriptionExpiredEvent(
                            TenantId: sub.TenantId,
                            EditionId: sub.EditionId,
                            EditionName: sub.Edition?.Name,
                            ExpiredAt: now
                        )
                    ),
                    ct
                );

                _logger.LogInformation(
                    "Subscription {SubId} for tenant {TenantId}: grace period expired",
                    sub.Id,
                    sub.TenantId
                );
            }

            // Save all changes
            if (expired > 0 || graceStarted > 0)
            {
                var dbContext =
                    scope.ServiceProvider.GetRequiredService<Persistence.EntitlementsDbContext>();
                await dbContext.SaveChangesAsync(ct);
            }

            _logger.LogInformation(
                "Trial reconciliation completed: {Expired} expired, {GraceStarted} in grace period",
                expired,
                graceStarted
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Trial reconciliation job failed");
            throw;
        }
    }
}
