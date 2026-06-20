using Core.Infrastructure.BackgroundJobs;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.BackgroundJobs;

/// <summary>
/// Schedules due commission retries and threshold rollups. All provider work is delegated
/// to <see cref="ICommissionChargeProcessor"/> so initial and retry behavior cannot diverge.
/// </summary>
public sealed class CommissionAutoChargeJob(
    IServiceScopeFactory scopeFactory,
    ILogger<CommissionAutoChargeJob> logger) : IAutoRegisteredJob
{
    private const int MaximumChargeAttempts = 3;

    /// <inheritdoc />
    public string JobId => "entitlements-commission-auto-charge";

    /// <inheritdoc />
    public string CronExpression => "0 6 * * *";

    /// <inheritdoc />
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        logger.LogInformation("[{JobId}] Starting commission retry and threshold sweep", JobId);
        await ProcessDueInvoicesAsync(cancellationToken);
        await CheckCommissionThresholdsAsync(cancellationToken);
    }

    private async Task ProcessDueInvoicesAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> invoiceIds;
        using (var discoveryScope = scopeFactory.CreateScope())
        {
            var repository = discoveryScope.ServiceProvider
                .GetRequiredService<ICommissionInvoiceRepository>();
            invoiceIds = (await repository.GetPendingForRetryAsync(
                    MaximumChargeAttempts,
                    cancellationToken))
                .Select(invoice => invoice.Id)
                .ToArray();
        }

        foreach (var invoiceId in invoiceIds)
        {
            using var scope = scopeFactory.CreateScope();
            try
            {
                var processor = scope.ServiceProvider
                    .GetRequiredService<ICommissionChargeProcessor>();
                var result = await processor.ProcessAsync(invoiceId, cancellationToken);

                if (result.Status == CommissionChargeProcessingStatus.Paid && result.StateChanged)
                {
                    await NotifyPaidAsync(scope.ServiceProvider, invoiceId, cancellationToken);
                }
                else if (result.Status == CommissionChargeProcessingStatus.Declined)
                {
                    await scope.ServiceProvider
                        .GetRequiredService<CommissionInvoiceEnforcementService>()
                        .EnforceIfExhaustedAsync(invoiceId, cancellationToken);
                }
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "Commission retry failed unexpectedly. InvoiceId={InvoiceId}",
                    invoiceId);
            }
        }
    }

    private async Task CheckCommissionThresholdsAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var serviceProvider = scope.ServiceProvider;
        var settings = await serviceProvider
            .GetRequiredService<IConnectPlatformSettingsRepository>()
            .GetAsync(cancellationToken);
        var threshold = settings?.CommissionInvoiceThresholdAmount ?? 0m;
        if (threshold <= 0)
            return;

        var unbilled = await serviceProvider
            .GetRequiredService<ICommissionLedgerRepository>()
            .GetAllUnbilledAsync(cancellationToken);
        var exceeded = unbilled
            .GroupBy(entry => new { entry.TenantId, entry.Currency })
            .Where(group => group.Sum(entry => entry.CommissionAmount) >= threshold)
            .Select(group => group.Key.TenantId)
            .Distinct()
            .ToArray();

        foreach (var tenantId in exceeded)
        {
            await CommissionInvoicingJob.RunRollupAsync(
                serviceProvider,
                CommissionInvoiceTrigger.Threshold,
                cancellationToken,
                tenantId);
        }
    }

    private static async Task NotifyPaidAsync(
        IServiceProvider serviceProvider,
        Guid invoiceId,
        CancellationToken cancellationToken)
    {
        var invoice = await serviceProvider
            .GetRequiredService<ICommissionInvoiceRepository>()
            .GetForSystemChargeAsync(invoiceId, cancellationToken);
        if (invoice is null)
            return;

        await serviceProvider
            .GetRequiredService<CommissionInvoiceNotificationService>()
            .NotifyAsync(
                CommissionInvoiceNotificationType.Paid,
                invoice,
                cancellationToken);
    }

}
