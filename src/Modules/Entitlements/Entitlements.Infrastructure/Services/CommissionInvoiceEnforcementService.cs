using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Applies overdue enforcement after confirmed declines exhaust retry policy. Unknown payment
/// outcomes never enter enforcement because they remain in reconciliation state.
/// </summary>
public sealed class CommissionInvoiceEnforcementService(
    ICommissionInvoiceRepository invoices,
    IEntitlementsUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    IPublisher publisher,
    CommissionInvoiceNotificationService notifier,
    ILogger<CommissionInvoiceEnforcementService> logger
)
{
    private const int MaximumChargeAttempts = 3;

    /// <summary>Marks and publishes one overdue transition when retry policy is exhausted.</summary>
    public async Task<bool> EnforceIfExhaustedAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default
    )
    {
        var invoice = await invoices.GetForSystemChargeAsync(invoiceId, cancellationToken);
        if (
            invoice is null
            || invoice.Status != CommissionInvoiceStatus.Pending
            || invoice.AutoChargeAttempts < MaximumChargeAttempts
            || invoice.DueDate > clock.UtcNow
        )
        {
            return false;
        }

        try
        {
            invoice.Status = CommissionInvoiceStatus.Overdue;
            invoices.Update(invoice);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            logger.LogInformation(
                "Concurrent commission overdue transition ignored. InvoiceId={InvoiceId}",
                invoiceId
            );
            return false;
        }

        await publisher.Publish(
            new Domain.Events.CommissionInvoiceOverdueEvent(
                invoice.Id,
                invoice.TenantId,
                invoice.TotalCommission,
                invoice.Currency.ToString(),
                invoice.InvoiceNumber,
                invoice.AutoChargeAttempts
            ),
            cancellationToken
        );
        await notifier.NotifyAsync(
            CommissionInvoiceNotificationType.Overdue,
            invoice,
            cancellationToken
        );
        return true;
    }
}
