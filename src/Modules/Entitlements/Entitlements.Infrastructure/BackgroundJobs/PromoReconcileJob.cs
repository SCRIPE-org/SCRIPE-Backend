using Core.Infrastructure.BackgroundJobs;
using Entitlements.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.BackgroundJobs;

/// <summary>
/// Nightly background job that reconciles all pending/failed promotions
/// for Stripe-enabled self-service editions with the Stripe Coupon + Promotion Code API.
///
/// Schedule: 02:30 UTC daily (off-peak; after SubscriptionReconciliationJob at 02:00).
///
/// What it does:
///   1. Calls IStripeCatalogSyncService.ReconcileAllAsync()
///   2. That service iterates Pending/Failed promotions on eligible editions
///   3. Each sync attempt creates or reuses a Stripe Coupon + optional Promotion Code
///   4. SyncStatus is updated to Synced or Failed; an OperationalAlert is raised on failure
///
/// Override cron in appsettings.json:
///   "BackgroundJobs": { "Jobs": { "entitlements-promo-reconcile": { "CronExpression": "30 2 * * *" } } }
/// </summary>
public sealed class PromoReconcileJob : IAutoRegisteredJob
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<PromoReconcileJob> _logger;

    public PromoReconcileJob(IServiceProvider serviceProvider, ILogger<PromoReconcileJob> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public string JobId => "entitlements-promo-reconcile";
    public string CronExpression => "30 2 * * *"; // 02:30 UTC daily

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("[{JobId}] Starting promo reconcile run...", JobId);

        using var scope = _serviceProvider.CreateScope();
        var syncService = scope.ServiceProvider.GetRequiredService<IStripeCatalogSyncService>();

        try
        {
            var synced = await syncService.ReconcileAllAsync(ct);
            _logger.LogInformation(
                "[{JobId}] Completed — {Count} promotions synced to Stripe",
                JobId,
                synced
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "[{JobId}] Promo reconcile failed with unhandled exception",
                JobId
            );
        }
    }
}
