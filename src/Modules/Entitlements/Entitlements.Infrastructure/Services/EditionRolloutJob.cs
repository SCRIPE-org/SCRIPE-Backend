using System.Text.Json;
using Core.Application.Events;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Background job that processes scheduled and staged edition version rollouts.
///
/// Runs every 5 minutes to:
/// 1. Find Pending versions with ScheduledAt &lt;= now → apply and mark Completed
/// 2. Find Rolling versions → expand canary to remaining tenants (Phase 2)
///
/// Note: AtRenewal versions are handled by the SubscriptionReconciliationJob
/// when subscriptions renew, not by this job.
/// </summary>
public sealed class EditionRolloutJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<EditionRolloutJob> _logger;
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    public EditionRolloutJob(IServiceScopeFactory scopeFactory, ILogger<EditionRolloutJob> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("EditionRolloutJob started. Interval: {Interval}", Interval);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessPendingRolloutsAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "EditionRolloutJob encountered an error.");
            }

            await Task.Delay(Interval, stoppingToken);
        }
    }

    private async Task ProcessPendingRolloutsAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var editionRepo = scope.ServiceProvider.GetRequiredService<IEditionRepository>();
        var subscriptionRepo = scope.ServiceProvider.GetRequiredService<ISubscriptionRepository>();
        var featureCache = scope.ServiceProvider.GetRequiredService<IFeatureCache>();
        var publisher = scope.ServiceProvider.GetRequiredService<IPublisher>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IEntitlementsUnitOfWork>();

        // Find all editions with pending scheduled versions
        var editions = await editionRepo.GetEditionsWithPendingVersionsAsync(ct);

        foreach (var edition in editions)
        {
            foreach (
                var version in edition.Versions.Where(v =>
                    v.Status == RolloutStatus.Pending
                    && v.RolloutStrategy == RolloutStrategy.Scheduled
                    && v.ScheduledAt.HasValue
                    && v.ScheduledAt.Value <= DateTime.UtcNow
                    && !v.IsDeleted
                )
            )
            {
                try
                {
                    // Apply version features to edition
                    // Snapshot stores RAW GUIDs (not encrypted)
                    var snapshot =
                        JsonSerializer.Deserialize<Dictionary<string, string>>(
                            version.FeatureValuesJson
                        ) ?? new Dictionary<string, string>();

                    foreach (var (featureIdStr, value) in snapshot)
                    {
                        if (Guid.TryParse(featureIdStr, out var featureId))
                        {
                            await editionRepo.UpsertFeatureValueAsync(
                                edition.Id,
                                featureId,
                                value,
                                ct
                            );
                        }
                    }

                    version.Status = RolloutStatus.Completed;
                    version.CompletedAt = DateTime.UtcNow;
                    edition.CurrentVersion = version.VersionNumber;

                    await unitOfWork.SaveChangesAsync(ct);

                    // Sync all tenants on this edition — publish SubscriptionChangedEvent
                    await SyncTenantsOnEditionAsync(
                        edition,
                        editionRepo,
                        subscriptionRepo,
                        featureCache,
                        publisher,
                        ct
                    );

                    _logger.LogInformation(
                        "Scheduled rollout completed: Edition {EditionId} → Version {Version}",
                        edition.Id,
                        version.VersionNumber
                    );
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Failed to apply scheduled version {VersionId} for edition {EditionId}",
                        version.Id,
                        edition.Id
                    );
                }
            }
        }
    }

    /// <summary>
    /// After applying version features, find all tenants subscribed to this edition
    /// and publish SubscriptionChangedEvent so Identity syncs their permissions.
    /// </summary>
    private async Task SyncTenantsOnEditionAsync(
        Edition edition,
        IEditionRepository editionRepo,
        ISubscriptionRepository subscriptionRepo,
        IFeatureCache featureCache,
        IPublisher publisher,
        CancellationToken ct
    )
    {
        var activeSubscriptions = await subscriptionRepo.GetActiveSubscriptionsByEditionAsync(
            edition.Id,
            ct
        );

        if (activeSubscriptions.Count == 0)
        {
            _logger.LogInformation(
                "No active subscriptions for edition {EditionId} — skipping tenant sync",
                edition.Id
            );
            return;
        }

        // Re-fetch edition with features loaded (the tracked entity may not have Feature nav loaded)
        var editionWithFeatures = await editionRepo.GetWithFeaturesAsync(edition.Id, ct);
        var effectiveFeatures = new Dictionary<string, string>();
        if (editionWithFeatures != null)
        {
            foreach (var ef in editionWithFeatures.Features.Where(f => !f.IsDeleted))
            {
                if (!string.IsNullOrEmpty(ef.Feature?.Name))
                    effectiveFeatures[ef.Feature.Name] = ef.Value;
            }
        }

        foreach (var sub in activeSubscriptions)
        {
            featureCache.InvalidateTenant(sub.TenantId);

            await publisher.Publish(
                new DomainEventNotification<SubscriptionChangedEvent>(
                    new SubscriptionChangedEvent(
                        TenantId: sub.TenantId,
                        EditionId: edition.Id,
                        EditionName: edition.Name,
                        EndDate: sub.EndDate,
                        EffectiveFeatures: effectiveFeatures,
                        AssignedByAdminId: Guid.Empty, // Background job — no admin context
                        BundleExpansions: null
                    )
                ),
                ct
            );

            _logger.LogInformation(
                "Published SubscriptionChangedEvent for tenant {TenantId} after scheduled rollout",
                sub.TenantId
            );
        }
    }
}
