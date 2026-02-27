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
/// Daily background job that handles subscription lifecycle:
///
///   1. Finds subscriptions with Status == Trialing and TrialEndsAt &lt; now
///   2. If GracePeriodEndsAt is set and &gt; now → transitions to GracePeriod (keeps active)
///   3. If GracePeriodEndsAt &lt;= now or not set → checks ExpiryBehavior:
///      a. Fallback: if edition has a fallback → cancel current, create Lifetime sub on fallback edition
///      b. Suspend (or no fallback): expire and publish SubscriptionExpiredEvent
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
        _logger.LogInformation("Subscription reconciliation job started");

        var now = DateTime.UtcNow;
        var expired = 0;
        var graceStarted = 0;
        var downgraded = 0;

        try
        {
            using var scope = _serviceProvider.CreateScope();
            var subscriptionRepo =
                scope.ServiceProvider.GetRequiredService<ISubscriptionRepository>();
            var editionRepo = scope.ServiceProvider.GetRequiredService<IEditionRepository>();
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
                    // Trial and grace period both expired → try fallback or expire
                    var wasDowngraded = await TryFallbackOrExpireAsync(
                        sub,
                        now,
                        subscriptionRepo,
                        editionRepo,
                        featureCache,
                        publisher,
                        ct
                    );

                    if (wasDowngraded)
                        downgraded++;
                    else
                        expired++;
                }
            }

            // Also check for expired grace periods on subscriptions still active
            var graceExpired = await subscriptionRepo.GetExpiredGracePeriodsAsync(now, ct);
            foreach (var sub in graceExpired)
            {
                var wasDowngraded = await TryFallbackOrExpireAsync(
                    sub,
                    now,
                    subscriptionRepo,
                    editionRepo,
                    featureCache,
                    publisher,
                    ct
                );

                if (wasDowngraded)
                    downgraded++;
                else
                    expired++;
            }

            // Save all changes
            if (expired > 0 || graceStarted > 0 || downgraded > 0)
            {
                var dbContext =
                    scope.ServiceProvider.GetRequiredService<Persistence.EntitlementsDbContext>();
                await dbContext.SaveChangesAsync(ct);
            }

            _logger.LogInformation(
                "Subscription reconciliation completed: {Expired} expired, {Downgraded} downgraded to fallback, {GraceStarted} in grace period",
                expired,
                downgraded,
                graceStarted
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Subscription reconciliation job failed");
            throw;
        }
    }

    /// <summary>
    /// Checks ExpiryBehavior and either downgrades to fallback edition or expires the subscription.
    /// Returns true if fallback downgrade was performed, false if expired normally.
    /// </summary>
    private async Task<bool> TryFallbackOrExpireAsync(
        TenantSubscription sub,
        DateTime now,
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo,
        IFeatureCache featureCache,
        IPublisher publisher,
        CancellationToken ct
    )
    {
        // Check if fallback downgrade should happen
        if (sub.ExpiryBehavior == ExpiryBehavior.Fallback && sub.Edition?.FallbackEditionId != null)
        {
            var fallbackEdition = await editionRepo.GetByIdAsync(
                sub.Edition.FallbackEditionId.Value,
                ct
            );

            if (fallbackEdition != null && !fallbackEdition.IsDeleted && !fallbackEdition.IsRetired)
            {
                // Cancel current subscription
                sub.Status = SubscriptionStatus.Expired;
                sub.EndDate = now;

                // Create new Lifetime subscription on fallback edition
                var fallbackSub = new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = sub.TenantId,
                    EditionId = fallbackEdition.Id,
                    Type = SubscriptionType.Lifetime,
                    Status = SubscriptionStatus.Active,
                    StartDate = now,
                    EndDate = null,
                    ExpiryBehavior = ExpiryBehavior.Suspend, // Fallback plan itself suspends on expiry
                    IsActive = true,
                    // Downgrade tracking (?? preserves original plan through cascading downgrades)
                    DowngradedFromEditionId = sub.DowngradedFromEditionId ?? sub.EditionId,
                    DowngradedFromType = sub.DowngradedFromType ?? sub.Type,
                    DowngradedFromEndDate = sub.DowngradedFromEndDate ?? sub.EndDate,
                    DowngradedAt = sub.DowngradedAt ?? now,
                };

                await subscriptionRepo.AddAsync(fallbackSub, ct);

                // Invalidate and re-sync with new edition features
                featureCache.InvalidateTenant(sub.TenantId);

                // Publish SubscriptionChangedEvent (NOT SubscriptionExpiredEvent)
                // so Identity module re-syncs permissions but does NOT deactivate the tenant
                var fallbackWithFeatures = await editionRepo.GetWithFeaturesAsync(
                    fallbackEdition.Id,
                    ct
                );
                var features = new Dictionary<string, string>();
                if (fallbackWithFeatures?.Features != null)
                {
                    foreach (var ef in fallbackWithFeatures.Features)
                    {
                        if (!string.IsNullOrEmpty(ef.Feature?.Name))
                            features[ef.Feature.Name] = ef.Value;
                    }
                }

                await publisher.Publish(
                    new DomainEventNotification<SubscriptionChangedEvent>(
                        new SubscriptionChangedEvent(
                            TenantId: sub.TenantId,
                            EditionId: fallbackEdition.Id,
                            EditionName: fallbackEdition.Name,
                            EndDate: null,
                            EffectiveFeatures: features
                        )
                    ),
                    ct
                );

                _logger.LogInformation(
                    "Subscription {SubId} for tenant {TenantId}: downgraded to fallback edition '{FallbackEdition}'",
                    sub.Id,
                    sub.TenantId,
                    fallbackEdition.Name
                );

                return true;
            }
        }

        // No fallback available or ExpiryBehavior == Suspend → expire normally
        sub.Status = SubscriptionStatus.Expired;
        sub.EndDate = now;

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
            "Subscription {SubId} for tenant {TenantId}: expired (trial/subscription + grace ended)",
            sub.Id,
            sub.TenantId
        );

        return false;
    }
}
