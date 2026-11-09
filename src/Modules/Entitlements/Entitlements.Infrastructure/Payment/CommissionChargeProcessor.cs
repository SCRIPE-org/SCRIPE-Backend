// FILE-EXCEPTION: file length
using Core.Application.Abstractions;
using Core.Application.Helpers;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Payment;

/// <summary>
/// Coordinates durable commission collection. Database reservation always precedes remote
/// charging, provider identity remains pinned per attempt, and unknown outcomes never create
/// a replacement attempt.
/// </summary>
public sealed class CommissionChargeProcessor(
    ICommissionInvoiceRepository invoices,
    ICommissionChargeAttemptRepository attempts,
    ICommissionLedgerRepository ledger,
    ISubscriptionRepository subscriptions,
    IEnumerable<ICommissionChargeGateway> gateways,
    IEntitlementsUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    ILogger<CommissionChargeProcessor> logger
) : ICommissionChargeProcessor
{
    private const int MaximumChargeAttempts = 3;
    private static readonly int[] RetryIntervalsDays = [1, 3, 7];
    private static readonly TimeSpan ReconciliationDelay = TimeSpan.FromMinutes(15);
    private readonly IReadOnlyDictionary<PaymentGatewayType, ICommissionChargeGateway> _gateways =
        gateways.ToDictionary(gateway => gateway.Gateway);

    /// <inheritdoc />
    public async Task<CommissionChargeProcessingResult> ProcessAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default
    )
    {
        var invoice = await invoices.GetForSystemChargeAsync(invoiceId, cancellationToken);
        if (invoice is null)
            return CommissionChargeProcessingResult.Skipped("Commission invoice was not found.");

        if (invoice.Status == CommissionInvoiceStatus.Paid)
            return CommissionChargeProcessingResult.Paid();

        if (invoice.Status is CommissionInvoiceStatus.Waived or CommissionInvoiceStatus.Overdue)
            return CommissionChargeProcessingResult.Skipped("Commission invoice is terminal.");

        if (invoice.Status != CommissionInvoiceStatus.Pending)
            return CommissionChargeProcessingResult.Skipped(
                "Commission invoice is not chargeable."
            );

        if (!IsAmountValid(invoice, out var validationReason))
            return await RecordInvoiceFailureAsync(invoice, validationReason!, cancellationToken);

        var subscription = await subscriptions.GetActiveBaseAsync(
            invoice.TenantId,
            cancellationToken
        );
        if (subscription is null || string.IsNullOrWhiteSpace(subscription.GatewayCustomerId))
        {
            return await RecordInvoiceFailureAsync(
                invoice,
                "Active subscription payment reference is unavailable.",
                cancellationToken
            );
        }

        var attempt = await attempts.GetLatestAsync(invoice.Id, cancellationToken);
        if (attempt?.Status == CommissionChargeAttemptStatus.Succeeded)
            return await FinalizePaidAsync(invoice, attempt, cancellationToken);

        if (
            attempt is not null
            && IsInFlight(attempt.Status)
            && attempt.Gateway != subscription.PaymentGateway
        )
        {
            return await MarkUnknownAsync(
                invoice,
                attempt,
                new(
                    CommissionGatewayChargeOutcome.Unknown,
                    FailureReason: "Subscription gateway changed during an unresolved charge; manual reconciliation required."
                ),
                cancellationToken
            );
        }

        if (attempt?.Status == CommissionChargeAttemptStatus.Declined)
        {
            if (attempt.Sequence >= MaximumChargeAttempts)
                return CommissionChargeProcessingResult.Declined(attempt.FailureReason);

            if (invoice.NextRetryAt > clock.UtcNow)
                return CommissionChargeProcessingResult.Skipped("Commission retry is not due yet.");

            attempt = null;
        }

        if (attempt is null)
        {
            attempt = await ReserveAttemptAsync(
                invoice,
                subscription.PaymentGateway,
                cancellationToken
            );
            if (attempt is null)
                return CommissionChargeProcessingResult.Skipped(
                    "Another worker reserved this commission charge."
                );
        }

        if (!_gateways.TryGetValue(attempt.Gateway, out var gateway))
        {
            return await MarkUnknownAsync(
                invoice,
                attempt,
                new(
                    CommissionGatewayChargeOutcome.Unknown,
                    FailureReason: $"Commission gateway {attempt.Gateway} is not supported."
                ),
                cancellationToken
            );
        }

        var gatewayResult = await gateway.ExecuteAsync(
            invoice,
            attempt,
            subscription.GatewayCustomerId,
            cancellationToken
        );

        return gatewayResult.Outcome switch
        {
            CommissionGatewayChargeOutcome.Succeeded => await MarkSucceededAsync(
                invoice,
                attempt,
                gatewayResult,
                cancellationToken
            ),
            CommissionGatewayChargeOutcome.Declined => await MarkDeclinedAsync(
                invoice,
                attempt,
                gatewayResult,
                cancellationToken
            ),
            CommissionGatewayChargeOutcome.Retryable => await MarkSafeRetryAsync(
                invoice,
                attempt,
                gatewayResult,
                cancellationToken
            ),
            _ => await MarkUnknownAsync(invoice, attempt, gatewayResult, cancellationToken),
        };
    }

    private async Task<CommissionChargeAttempt?> ReserveAttemptAsync(
        CommissionInvoice invoice,
        PaymentGatewayType gateway,
        CancellationToken cancellationToken
    )
    {
        var latest = await attempts.GetLatestAsync(invoice.Id, cancellationToken);
        var sequence = (latest?.Sequence ?? 0) + 1;
        var attempt = new CommissionChargeAttempt
        {
            TenantId = invoice.TenantId,
            CommissionInvoiceId = invoice.Id,
            Sequence = sequence,
            Gateway = gateway,
            IdempotencyKey = $"scripe-commission-{invoice.Id:N}-{sequence}",
            Amount = invoice.TotalCommission,
            Currency = invoice.Currency,
            Status = CommissionChargeAttemptStatus.Reserved,
        };

        await attempts.AddAsync(attempt, cancellationToken);
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return attempt;
        }
        catch (DbUpdateException exception)
        {
            logger.LogInformation(
                exception,
                "Concurrent commission charge reservation rejected. InvoiceId={InvoiceId}, Sequence={Sequence}",
                invoice.Id,
                sequence
            );
            return null;
        }
    }

    private async Task<CommissionChargeProcessingResult> MarkSucceededAsync(
        CommissionInvoice invoice,
        CommissionChargeAttempt attempt,
        CommissionGatewayChargeResult gatewayResult,
        CancellationToken cancellationToken
    )
    {
        attempt.GatewayTransactionId = gatewayResult.TransactionId ?? attempt.GatewayTransactionId;
        attempt.GatewayOrderId = gatewayResult.OrderId ?? attempt.GatewayOrderId;
        attempt.Status = CommissionChargeAttemptStatus.Succeeded;
        attempt.FailureReason = null;
        attempt.CompletedAt = clock.UtcNow;
        attempt.LastReconciledAt = clock.UtcNow;
        attempt.ConcurrencyStamp = Guid.NewGuid();
        return await FinalizePaidAsync(invoice, attempt, cancellationToken);
    }

    private async Task<CommissionChargeProcessingResult> FinalizePaidAsync(
        CommissionInvoice invoice,
        CommissionChargeAttempt attempt,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await unitOfWork.ExecuteInTransactionAsync(
                async transactionCancellationToken =>
                {
                    invoice.Status = CommissionInvoiceStatus.Paid;
                    invoice.PaidAt ??= clock.UtcNow;
                    invoice.ChargeGateway = attempt.Gateway;
                    invoice.ChargeGatewayTxId = attempt.GatewayTransactionId;
                    invoice.AutoChargeAttempts = Math.Max(
                        invoice.AutoChargeAttempts,
                        attempt.Sequence
                    );
                    invoice.LastChargeFailureReason = null;
                    invoice.NextRetryAt = null;

                    var entries = await ledger.GetByInvoiceAsync(
                        invoice.Id,
                        transactionCancellationToken
                    );
                    await ledger.MarkAsPaidAsync(
                        entries.Select(entry => entry.Id),
                        transactionCancellationToken
                    );
                    await unitOfWork.SaveChangesAsync(transactionCancellationToken);
                },
                cancellationToken
            );

            logger.LogInformation(
                "Commission payment completed. InvoiceId={InvoiceId}, AttemptId={AttemptId}, Gateway={Gateway}",
                invoice.Id,
                attempt.Id,
                attempt.Gateway
            );
            return CommissionChargeProcessingResult.Paid(stateChanged: true);
        }
        catch (DbUpdateConcurrencyException)
        {
            return CommissionChargeProcessingResult.AwaitingReconciliation(
                "Concurrent commission completion detected; state will be reloaded."
            );
        }
    }

    private async Task<CommissionChargeProcessingResult> MarkDeclinedAsync(
        CommissionInvoice invoice,
        CommissionChargeAttempt attempt,
        CommissionGatewayChargeResult gatewayResult,
        CancellationToken cancellationToken
    )
    {
        var now = clock.UtcNow;
        attempt.GatewayTransactionId = gatewayResult.TransactionId ?? attempt.GatewayTransactionId;
        attempt.GatewayOrderId = gatewayResult.OrderId ?? attempt.GatewayOrderId;
        attempt.Status = CommissionChargeAttemptStatus.Declined;
        attempt.FailureReason = Sanitize(gatewayResult.FailureReason, "Payment was declined.");
        attempt.CompletedAt = now;
        attempt.LastReconciledAt = now;
        attempt.ConcurrencyStamp = Guid.NewGuid();

        invoice.AutoChargeAttempts = Math.Max(invoice.AutoChargeAttempts, attempt.Sequence);
        invoice.LastChargeAttemptAt = now;
        invoice.LastChargeFailureReason = attempt.FailureReason;
        invoice.NextRetryAt =
            attempt.Sequence < MaximumChargeAttempts
                ? now.AddDays(RetryIntervalsDays[attempt.Sequence - 1])
                : null;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return CommissionChargeProcessingResult.Declined(attempt.FailureReason);
    }

    private async Task<CommissionChargeProcessingResult> MarkSafeRetryAsync(
        CommissionInvoice invoice,
        CommissionChargeAttempt attempt,
        CommissionGatewayChargeResult gatewayResult,
        CancellationToken cancellationToken
    )
    {
        attempt.GatewayOrderId = gatewayResult.OrderId ?? attempt.GatewayOrderId;
        attempt.FailureReason = Sanitize(
            gatewayResult.FailureReason,
            "Provider preparation failed safely."
        );
        attempt.ConcurrencyStamp = Guid.NewGuid();
        invoice.LastChargeFailureReason = attempt.FailureReason;
        invoice.NextRetryAt = clock.UtcNow.Add(ReconciliationDelay);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return CommissionChargeProcessingResult.Skipped(attempt.FailureReason);
    }

    private async Task<CommissionChargeProcessingResult> MarkUnknownAsync(
        CommissionInvoice invoice,
        CommissionChargeAttempt attempt,
        CommissionGatewayChargeResult gatewayResult,
        CancellationToken cancellationToken
    )
    {
        attempt.GatewayTransactionId = gatewayResult.TransactionId ?? attempt.GatewayTransactionId;
        attempt.GatewayOrderId = gatewayResult.OrderId ?? attempt.GatewayOrderId;
        attempt.Status = CommissionChargeAttemptStatus.RequiresReview;
        attempt.FailureReason = Sanitize(
            gatewayResult.FailureReason,
            "Payment outcome unknown; reconciliation required."
        );
        attempt.LastReconciledAt = clock.UtcNow;
        attempt.ConcurrencyStamp = Guid.NewGuid();
        invoice.LastChargeFailureReason = attempt.FailureReason;
        invoice.NextRetryAt = clock.UtcNow.Add(ReconciliationDelay);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return CommissionChargeProcessingResult.AwaitingReconciliation(attempt.FailureReason);
    }

    private async Task<CommissionChargeProcessingResult> RecordInvoiceFailureAsync(
        CommissionInvoice invoice,
        string reason,
        CancellationToken cancellationToken
    )
    {
        invoice.LastChargeFailureReason = Sanitize(reason, "Commission invoice is not chargeable.");
        invoice.NextRetryAt = clock.UtcNow.Add(ReconciliationDelay);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return CommissionChargeProcessingResult.Skipped(invoice.LastChargeFailureReason);
    }

    private static bool IsAmountValid(CommissionInvoice invoice, out string? reason)
    {
        if (invoice.TotalCommission <= 0)
        {
            reason = "Commission amount must be greater than zero.";
            return false;
        }

        var digits = CurrencyHelper.GetMinorUnitDigits(invoice.Currency.ToString());
        if (
            decimal.Round(invoice.TotalCommission, digits, MidpointRounding.AwayFromZero)
            != invoice.TotalCommission
        )
        {
            reason = "Commission amount exceeds currency minor-unit precision.";
            return false;
        }

        reason = null;
        return true;
    }

    private static bool IsInFlight(CommissionChargeAttemptStatus status) =>
        status
            is CommissionChargeAttemptStatus.Reserved
                or CommissionChargeAttemptStatus.OrderCreated
                or CommissionChargeAttemptStatus.Charging
                or CommissionChargeAttemptStatus.RequiresReview;

    private static string Sanitize(string? reason, string fallback)
    {
        var value = string.IsNullOrWhiteSpace(reason) ? fallback : reason;
        var sanitized = value.Replace("\r", " ").Replace("\n", " ").Trim();
        return sanitized.Length <= 1000 ? sanitized : sanitized[..1000];
    }
}
