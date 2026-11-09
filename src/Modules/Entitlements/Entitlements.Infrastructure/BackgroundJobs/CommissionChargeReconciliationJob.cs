using Core.Application.Abstractions;
using Core.Infrastructure.BackgroundJobs;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.BackgroundJobs;

/// <summary>
/// Reconciles commission attempts whose provider outcome may be unknown. The job never creates
/// a replacement attempt; it advances the exact durable attempt through the shared processor.
/// </summary>
public sealed class CommissionChargeReconciliationJob(
    IServiceScopeFactory scopeFactory,
    IDateTimeProvider clock,
    ILogger<CommissionChargeReconciliationJob> logger
) : IAutoRegisteredJob
{
    private static readonly TimeSpan MinimumUnresolvedAge = TimeSpan.FromMinutes(5);
    private const int BatchSize = 100;

    /// <inheritdoc />
    public string JobId => "entitlements-commission-charge-reconciliation";

    /// <inheritdoc />
    public string CronExpression => "*/10 * * * *";

    /// <inheritdoc />
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<(Guid InvoiceId, Guid AttemptId)> unresolved;
        using (var discoveryScope = scopeFactory.CreateScope())
        {
            var attempts =
                discoveryScope.ServiceProvider.GetRequiredService<ICommissionChargeAttemptRepository>();
            unresolved = (
                await attempts.GetUnresolvedAsync(
                    clock.UtcNow.Subtract(MinimumUnresolvedAge),
                    BatchSize,
                    cancellationToken
                )
            )
                .Select(attempt => (attempt.CommissionInvoiceId, attempt.Id))
                .ToArray();
        }

        foreach (var (invoiceId, attemptId) in unresolved)
        {
            using var scope = scopeFactory.CreateScope();
            try
            {
                var result = await scope
                    .ServiceProvider.GetRequiredService<ICommissionChargeProcessor>()
                    .ProcessAsync(invoiceId, cancellationToken);

                if (result.Status == CommissionChargeProcessingStatus.Paid && result.StateChanged)
                {
                    var invoice = await scope
                        .ServiceProvider.GetRequiredService<ICommissionInvoiceRepository>()
                        .GetForSystemChargeAsync(invoiceId, cancellationToken);
                    if (invoice is not null)
                    {
                        await scope
                            .ServiceProvider.GetRequiredService<CommissionInvoiceNotificationService>()
                            .NotifyAsync(
                                CommissionInvoiceNotificationType.Paid,
                                invoice,
                                cancellationToken
                            );
                    }
                }
                else if (result.Status == CommissionChargeProcessingStatus.Declined)
                {
                    await scope
                        .ServiceProvider.GetRequiredService<CommissionInvoiceEnforcementService>()
                        .EnforceIfExhaustedAsync(invoiceId, cancellationToken);
                }
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "Commission attempt reconciliation failed. InvoiceId={InvoiceId}, AttemptId={AttemptId}",
                    invoiceId,
                    attemptId
                );
            }
        }
    }
}
