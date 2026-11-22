using Core.Application.Abstractions;
using Core.Application.Helpers;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Payment;

/// <summary>
/// Paymob-first commission executor. Order creation, order-ID persistence, and token charge
/// are separate durable steps so an interrupted charge is reconciled instead of repeated.
/// </summary>
public sealed class PaymobCommissionChargeGateway(
    IPaymobRecurringChargeClient paymob,
    IEntitlementsUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    ILogger<PaymobCommissionChargeGateway> logger
) : ICommissionChargeGateway
{
    /// <inheritdoc />
    public PaymentGatewayType Gateway => PaymentGatewayType.Paymob;

    /// <inheritdoc />
    public async Task<CommissionGatewayChargeResult> ExecuteAsync(
        CommissionInvoice invoice,
        CommissionChargeAttempt attempt,
        string gatewayCustomerId,
        CancellationToken cancellationToken = default
    )
    {
        var currencyCode = attempt.Currency.ToString().ToUpperInvariant();
        var amountInSmallestUnit = CurrencyHelper.ToSmallestUnit(attempt.Amount, currencyCode);

        if (
            attempt.Status
            is CommissionChargeAttemptStatus.Charging
                or CommissionChargeAttemptStatus.RequiresReview
        )
        {
            return await ReconcileAsync(
                attempt,
                amountInSmallestUnit,
                currencyCode,
                cancellationToken
            );
        }

        if (attempt.Status == CommissionChargeAttemptStatus.Reserved)
        {
            MarkPossibleCharge(invoice, attempt);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            try
            {
                var orderId = await paymob.CreateOrderAsync(
                    amountInSmallestUnit,
                    currencyCode,
                    BuildMerchantOrderId(attempt.Id),
                    cancellationToken
                );
                attempt.GatewayOrderId = orderId.ToString();
                attempt.Status = CommissionChargeAttemptStatus.OrderCreated;
                attempt.ConcurrencyStamp = Guid.NewGuid();
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }
            catch (Exception exception)
                when (exception
                        is HttpRequestException
                            or InvalidOperationException
                            or TaskCanceledException
                )
            {
                logger.LogWarning(
                    "Paymob commission order creation outcome uncertain. InvoiceId={InvoiceId}, AttemptId={AttemptId}",
                    invoice.Id,
                    attempt.Id
                );
                return new(
                    CommissionGatewayChargeOutcome.Unknown,
                    OrderId: attempt.GatewayOrderId,
                    FailureReason: "Paymob order creation outcome unavailable; manual reconciliation required."
                );
            }
        }

        if (
            attempt.Status != CommissionChargeAttemptStatus.OrderCreated
            || !long.TryParse(attempt.GatewayOrderId, out var persistedOrderId)
        )
        {
            return new(
                CommissionGatewayChargeOutcome.Unknown,
                OrderId: attempt.GatewayOrderId,
                FailureReason: "Paymob order reference is unavailable; manual reconciliation required."
            );
        }

        string paymentKey;
        try
        {
            paymentKey = await paymob.CreatePaymentKeyAsync(
                persistedOrderId,
                amountInSmallestUnit,
                currencyCode,
                cancellationToken
            );
        }
        catch (Exception exception)
            when (exception
                    is HttpRequestException
                        or InvalidOperationException
                        or TaskCanceledException
            )
        {
            logger.LogWarning(
                "Paymob commission payment key unavailable before charge. InvoiceId={InvoiceId}, AttemptId={AttemptId}",
                invoice.Id,
                attempt.Id
            );
            return new(
                CommissionGatewayChargeOutcome.Retryable,
                OrderId: attempt.GatewayOrderId,
                FailureReason: "Paymob payment key unavailable before charge; safe retry scheduled."
            );
        }

        MarkPossibleCharge(invoice, attempt);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var charge = await paymob.ChargeTokenAsync(
            gatewayCustomerId,
            paymentKey,
            cancellationToken
        );

        return charge.Outcome switch
        {
            PaymobChargeOutcome.Succeeded => new(
                CommissionGatewayChargeOutcome.Succeeded,
                charge.TransactionId,
                attempt.GatewayOrderId
            ),
            PaymobChargeOutcome.Declined => new(
                CommissionGatewayChargeOutcome.Declined,
                charge.TransactionId,
                attempt.GatewayOrderId,
                charge.FailureReason
            ),
            _ => new(
                CommissionGatewayChargeOutcome.Unknown,
                charge.TransactionId,
                attempt.GatewayOrderId,
                charge.FailureReason
            ),
        };
    }

    private async Task<CommissionGatewayChargeResult> ReconcileAsync(
        CommissionChargeAttempt attempt,
        long amountInSmallestUnit,
        string currencyCode,
        CancellationToken cancellationToken
    )
    {
        if (!long.TryParse(attempt.GatewayOrderId, out var orderId))
        {
            return new(
                CommissionGatewayChargeOutcome.Unknown,
                OrderId: attempt.GatewayOrderId,
                FailureReason: "Paymob order ID is missing; manual reconciliation required."
            );
        }

        var status = await paymob.GetOrderStatusAsync(
            orderId,
            amountInSmallestUnit,
            currencyCode,
            cancellationToken
        );

        return status.State switch
        {
            PaymobOrderState.Succeeded => new(
                CommissionGatewayChargeOutcome.Succeeded,
                status.TransactionId,
                attempt.GatewayOrderId
            ),
            PaymobOrderState.Failed => new(
                CommissionGatewayChargeOutcome.Declined,
                status.TransactionId,
                attempt.GatewayOrderId,
                status.FailureReason
            ),
            _ => new(
                CommissionGatewayChargeOutcome.Unknown,
                status.TransactionId,
                attempt.GatewayOrderId,
                status.FailureReason ?? "Paymob order remains unresolved."
            ),
        };
    }

    private void MarkPossibleCharge(CommissionInvoice invoice, CommissionChargeAttempt attempt)
    {
        var now = clock.UtcNow;
        attempt.Status = CommissionChargeAttemptStatus.Charging;
        attempt.ChargeStartedAt ??= now;
        attempt.ConcurrencyStamp = Guid.NewGuid();
        invoice.AutoChargeAttempts = Math.Max(invoice.AutoChargeAttempts, attempt.Sequence);
        invoice.LastChargeAttemptAt = now;
        invoice.ChargeGateway = PaymentGatewayType.Paymob;
    }

    private static string BuildMerchantOrderId(Guid attemptId) =>
        $"scripe-commission-{attemptId:N}";
}
