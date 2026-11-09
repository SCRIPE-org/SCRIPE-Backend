using Core.Application.Abstractions;
using Core.Domain.Enums;
using Core.Infrastructure.BackgroundJobs;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.BackgroundJobs;

/// <summary>
/// Creates monthly or threshold commission invoices by atomically claiming unbilled ledger
/// rows, then delegates payment to the shared durable charge processor.
/// </summary>
public sealed class CommissionInvoicingJob(
    IServiceScopeFactory scopeFactory,
    ILogger<CommissionInvoicingJob> logger
) : IAutoRegisteredJob
{
    private const int DefaultGraceDays = 7;

    /// <inheritdoc />
    public string JobId => "entitlements-commission-invoicing";

    /// <inheritdoc />
    public string CronExpression => "0 2 1 * *";

    /// <inheritdoc />
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        logger.LogInformation("[{JobId}] Starting monthly commission invoice rollup", JobId);
        using var scope = scopeFactory.CreateScope();
        await RunRollupAsync(
            scope.ServiceProvider,
            CommissionInvoiceTrigger.Monthly,
            cancellationToken
        );
    }

    /// <summary>
    /// Runs rollup for all tenants or one threshold-triggered tenant. Each tenant/currency
    /// group receives an independent DI scope so a failed EF transaction cannot poison later work.
    /// </summary>
    public static async Task RunRollupAsync(
        IServiceProvider serviceProvider,
        CommissionInvoiceTrigger trigger,
        CancellationToken cancellationToken,
        Guid? specificTenantId = null
    )
    {
        var logger = serviceProvider.GetRequiredService<ILogger<CommissionInvoicingJob>>();
        var scopeFactory = serviceProvider.GetRequiredService<IServiceScopeFactory>();
        var discoveryLedger = serviceProvider.GetRequiredService<ICommissionLedgerRepository>();
        var unbilled = specificTenantId.HasValue
            ? await discoveryLedger.GetUnbilledByTenantAsync(
                specificTenantId.Value,
                cancellationToken
            )
            : await discoveryLedger.GetAllUnbilledAsync(cancellationToken);

        var groups = unbilled
            .GroupBy(entry => new { entry.TenantId, entry.Currency })
            .Select(group => group.ToArray())
            .ToArray();

        foreach (var entries in groups)
        {
            using var scope = scopeFactory.CreateScope();
            try
            {
                await CreateInvoiceAndStartCollectionAsync(
                    scope.ServiceProvider,
                    entries,
                    trigger,
                    cancellationToken
                );
            }
            catch (DbUpdateConcurrencyException)
            {
                logger.LogInformation(
                    "Commission ledger rows were claimed by another worker. TenantId={TenantId}, Currency={Currency}",
                    entries[0].TenantId,
                    entries[0].Currency
                );
            }
            catch (DbUpdateException exception)
            {
                logger.LogWarning(
                    exception,
                    "Commission invoice reservation conflicted. TenantId={TenantId}, Currency={Currency}",
                    entries[0].TenantId,
                    entries[0].Currency
                );
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "Commission invoice rollup failed. TenantId={TenantId}, Currency={Currency}",
                    entries[0].TenantId,
                    entries[0].Currency
                );
            }
        }
    }

    private static async Task CreateInvoiceAndStartCollectionAsync(
        IServiceProvider serviceProvider,
        IReadOnlyList<CommissionLedgerEntry> entries,
        CommissionInvoiceTrigger trigger,
        CancellationToken cancellationToken
    )
    {
        var clock = serviceProvider.GetRequiredService<IDateTimeProvider>();
        var invoices = serviceProvider.GetRequiredService<ICommissionInvoiceRepository>();
        var ledger = serviceProvider.GetRequiredService<ICommissionLedgerRepository>();
        var subscriptions = serviceProvider.GetRequiredService<ISubscriptionRepository>();
        var unitOfWork = serviceProvider.GetRequiredService<IEntitlementsUnitOfWork>();
        var processor = serviceProvider.GetRequiredService<ICommissionChargeProcessor>();
        var notifier = serviceProvider.GetRequiredService<CommissionInvoiceNotificationService>();

        var now = clock.UtcNow;
        var tenantId = entries[0].TenantId;
        var currency = entries[0].Currency;
        var activeSubscription = await subscriptions.GetActiveBaseAsync(
            tenantId,
            cancellationToken
        );
        var sequence = await invoices.GetNextSequenceNumberAsync(cancellationToken);
        var invoice = new CommissionInvoice
        {
            TenantId = tenantId,
            InvoiceNumber = $"CINV-{now:yyyy}-{sequence:D5}",
            SequenceNumber = sequence,
            PeriodStart =
                trigger == CommissionInvoiceTrigger.Monthly
                    ? new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-1)
                    : entries.Min(entry => entry.CreatedAt),
            PeriodEnd = now,
            TotalCommission = entries.Sum(entry => entry.CommissionAmount),
            Currency = currency,
            Status = CommissionInvoiceStatus.Pending,
            DueDate = now.AddDays(DefaultGraceDays),
            ChargeGateway = activeSubscription?.PaymentGateway ?? PaymentGatewayType.Paymob,
            Trigger = trigger,
        };

        await unitOfWork.ExecuteInTransactionAsync(
            async transactionCancellationToken =>
            {
                await invoices.AddAsync(invoice, transactionCancellationToken);
                await unitOfWork.SaveChangesAsync(transactionCancellationToken);

                var claimed = await ledger.MarkAsInvoicedAsync(
                    entries.Select(entry => entry.Id),
                    invoice.Id,
                    transactionCancellationToken
                );
                if (claimed != entries.Count)
                {
                    throw new DbUpdateConcurrencyException(
                        "One or more commission ledger entries were already claimed."
                    );
                }
            },
            cancellationToken
        );

        var result = await processor.ProcessAsync(invoice.Id, cancellationToken);
        if (result.Status == CommissionChargeProcessingStatus.Paid && result.StateChanged)
        {
            await notifier.NotifyAsync(
                CommissionInvoiceNotificationType.Paid,
                invoice,
                cancellationToken
            );
            return;
        }

        await notifier.NotifyAsync(
            CommissionInvoiceNotificationType.Created,
            invoice,
            cancellationToken
        );
    }
}
