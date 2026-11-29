using Core.Application.Abstractions;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Infrastructure.Payment;

/// <summary>
/// Stripe commission executor using a stable request idempotency key. Unknown requests are
/// reconciled by PaymentIntent ID or replayed with the same key only inside Stripe's safe window.
/// </summary>
public sealed class StripeCommissionChargeGateway(
    ICommissionStripeChargeClient stripe,
    IEntitlementsUnitOfWork unitOfWork,
    IDateTimeProvider clock
) : ICommissionChargeGateway
{
    private static readonly TimeSpan MaximumIdempotentReplayAge = TimeSpan.FromHours(23);

    /// <inheritdoc />
    public PaymentGatewayType Gateway => PaymentGatewayType.Stripe;

    /// <inheritdoc />
    public async Task<CommissionGatewayChargeResult> ExecuteAsync(
        CommissionInvoice invoice,
        CommissionChargeAttempt attempt,
        string gatewayCustomerId,
        CancellationToken cancellationToken = default
    )
    {
        CommissionStripeChargeResult result;

        if (!string.IsNullOrWhiteSpace(attempt.GatewayTransactionId))
        {
            result = await stripe.GetStatusAsync(attempt.GatewayTransactionId, cancellationToken);
            return Map(result);
        }

        if (
            attempt.Status
            is CommissionChargeAttemptStatus.Charging
                or CommissionChargeAttemptStatus.RequiresReview
        )
        {
            var startedAt = attempt.ChargeStartedAt ?? attempt.CreatedAt;
            if (clock.UtcNow - startedAt > MaximumIdempotentReplayAge)
            {
                return new(
                    CommissionGatewayChargeOutcome.Unknown,
                    FailureReason: "Stripe idempotency replay window elapsed; manual reconciliation required."
                );
            }
        }
        else if (attempt.Status != CommissionChargeAttemptStatus.Reserved)
        {
            return new(
                CommissionGatewayChargeOutcome.Unknown,
                FailureReason: "Stripe attempt state cannot initiate a charge."
            );
        }

        MarkPossibleCharge(invoice, attempt);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        result = await stripe.ChargeAsync(
            invoice.Id,
            invoice.InvoiceNumber,
            invoice.TenantId,
            attempt.Amount,
            attempt.Currency,
            gatewayCustomerId,
            attempt.IdempotencyKey,
            attempt.Sequence,
            cancellationToken
        );
        return Map(result);
    }

    private void MarkPossibleCharge(CommissionInvoice invoice, CommissionChargeAttempt attempt)
    {
        var now = clock.UtcNow;
        attempt.Status = CommissionChargeAttemptStatus.Charging;
        attempt.ChargeStartedAt ??= now;
        attempt.ConcurrencyStamp = Guid.NewGuid();
        invoice.AutoChargeAttempts = Math.Max(invoice.AutoChargeAttempts, attempt.Sequence);
        invoice.LastChargeAttemptAt = now;
        invoice.ChargeGateway = PaymentGatewayType.Stripe;
    }

    private static CommissionGatewayChargeResult Map(CommissionStripeChargeResult result) =>
        result.Outcome switch
        {
            CommissionStripeChargeOutcome.Succeeded => new(
                CommissionGatewayChargeOutcome.Succeeded,
                result.PaymentIntentId
            ),
            CommissionStripeChargeOutcome.Declined => new(
                CommissionGatewayChargeOutcome.Declined,
                result.PaymentIntentId,
                FailureReason: result.FailureReason
            ),
            _ => new(
                CommissionGatewayChargeOutcome.Unknown,
                result.PaymentIntentId,
                FailureReason: result.FailureReason
            ),
        };
}
