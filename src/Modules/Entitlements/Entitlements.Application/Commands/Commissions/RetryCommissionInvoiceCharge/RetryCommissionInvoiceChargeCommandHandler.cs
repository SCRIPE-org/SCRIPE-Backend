using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Commissions.RetryCommissionInvoiceCharge;

/// <summary>Schedules a safe commission retry without resetting durable attempt history.</summary>
/// <summary>
/// Represents the RetryCommissionInvoiceChargeCommandHandler type.
/// </summary>
public sealed class RetryCommissionInvoiceChargeCommandHandler(
    ICommissionInvoiceRepository invoices,
    ICommissionChargeAttemptRepository attempts,
    IEntitlementsUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    ICurrentUser currentUser,
    IIdEncryptionService idEncryption
) : IRequestHandler<RetryCommissionInvoiceChargeCommand, Result>
{
    private const int MaximumChargeAttempts = 3;

    /// <inheritdoc />
    public async Task<Result> Handle(
        RetryCommissionInvoiceChargeCommand request,
        CancellationToken cancellationToken
    )
    {
        var decryptedInvoiceId = idEncryption.TryDecrypt(request.InvoiceId);
        if (decryptedInvoiceId is null)
            return Result.Failure(Error.Validation("Invoice.InvalidId", "Invalid invoice ID."));
        var invoiceId = decryptedInvoiceId.Value;

        // GetForSystemChargeAsync is a system/job-only fetch (IgnoreQueryFilters, no tenant
        // predicate) reused here from an ordinary HTTP endpoint — without this check, any
        // admin holding commissions.manage could force-retry ANY tenant's commission invoice
        // by id. See SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-3.
        var invoice = await invoices.GetForSystemChargeAsync(invoiceId, cancellationToken);
        if (invoice is null)
            return Result.Failure(Error.NotFound("Invoice.NotFound", "Invoice not found."));

        if (currentUser.TenantId.HasValue)
        {
            if (invoice.TenantId != currentUser.TenantId)
                return Result.Failure(Error.NotFound("Invoice.NotFound", "Invoice not found."));
        }
        else if (!currentUser.IsSystemProtectedAdmin)
        {
            return Result.Failure(Error.NotFound("Invoice.NotFound", "Invoice not found."));
        }

        if (invoice.Status is CommissionInvoiceStatus.Paid or CommissionInvoiceStatus.Waived)
        {
            return Result.Failure(
                Error.Validation(
                    "Invoice.InvalidStatus",
                    "Paid or waived invoices cannot be retried."
                )
            );
        }

        var latest = await attempts.GetLatestAsync(invoice.Id, cancellationToken);
        if (
            latest?.Status
            is CommissionChargeAttemptStatus.Charging
                or CommissionChargeAttemptStatus.RequiresReview
        )
        {
            return Result.Failure(
                Error.Conflict(
                    "Invoice.ReconciliationRequired",
                    "Payment outcome is unresolved. Reconcile the existing provider attempt before retrying."
                )
            );
        }

        if (latest?.Status == CommissionChargeAttemptStatus.Succeeded)
        {
            return Result.Failure(
                Error.Conflict(
                    "Invoice.PaymentAlreadySucceeded",
                    "Provider payment already succeeded and awaits local reconciliation."
                )
            );
        }

        if ((latest?.Sequence ?? invoice.AutoChargeAttempts) >= MaximumChargeAttempts)
        {
            return Result.Failure(
                Error.Conflict(
                    "Invoice.RetryPolicyExhausted",
                    "Automatic retry policy is exhausted. Verify provider status and payment method before manual recovery."
                )
            );
        }

        invoice.Status = CommissionInvoiceStatus.Pending;
        invoice.NextRetryAt = clock.UtcNow;
        invoice.LastChargeFailureReason = latest?.FailureReason;
        invoices.Update(invoice);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
