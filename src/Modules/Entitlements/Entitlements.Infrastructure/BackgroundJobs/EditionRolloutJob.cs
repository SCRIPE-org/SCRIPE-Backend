using System.Text.Json;
using Core.Application.Events;
using Core.Domain.Events;
using Core.Infrastructure.BackgroundJobs;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.BackgroundJobs;

/// <summary>
/// Background job that processes scheduled and staged edition version rollouts.
/// </summary>
public sealed class EditionRolloutJob : IAutoRegisteredJob
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<EditionRolloutJob> _logger;

    public EditionRolloutJob(
        IServiceProvider serviceProvider,
        ILogger<EditionRolloutJob> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public string JobId => "entitlements-edition-rollout";
    public string CronExpression => "*/5 * * * *";

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        _logger.LogDebug("[{JobId}] Checking for pending edition rollouts...", JobId);

        using var scope = _serviceProvider.CreateScope();
        var editionRepo = scope.ServiceProvider.GetRequiredService<IEditionRepository>();
        var subscriptionRepo = scope.ServiceProvider.GetRequiredService<ISubscriptionRepository>();
        var featureCache = scope.ServiceProvider.GetRequiredService<IFeatureCache>();
        var publisher = scope.ServiceProvider.GetRequiredService<IPublisher>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IEntitlementsUnitOfWork>();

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

                    await SyncTenantsOnEditionAsync(
                        edition,
                        editionRepo,
                        subscriptionRepo,
                        featureCache,
                        publisher,
                        ct
                    );

                    _logger.LogInformation(
                        "[{JobId}] Scheduled rollout completed: Edition {EditionId} to Version {Version}",
                        JobId,
                        edition.Id,
                        version.VersionNumber
                    );
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "[{JobId}] Failed to apply scheduled version {VersionId} for edition {EditionId}",
                        JobId,
                        version.Id,
                        edition.Id
                    );
                }
            }
        }
    }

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
                "No active subscriptions for edition {EditionId}; skipping tenant sync",
                edition.Id
            );
            return;
        }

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
                        AssignedByAdminId: Guid.Empty,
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
