using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Background job that processes scheduled and staged edition version rollouts.
///
/// Runs every 5 minutes to:
/// 1. Find Pending versions with ScheduledAt <= now → apply and mark Completed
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
                    var snapshot =
                        System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(
                            version.FeatureValuesJson
                        )
                        ?? new Dictionary<string, string>();

                    foreach (var (featureIdStr, value) in snapshot)
                    {
                        // Note: feature IDs in snapshot are encrypted — need decryption
                        // But since this is a background job without IIdEncryptionService,
                        // we store raw GUIDs in the snapshot instead for internal use.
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

        await unitOfWork.SaveChangesAsync(ct);
    }
}
