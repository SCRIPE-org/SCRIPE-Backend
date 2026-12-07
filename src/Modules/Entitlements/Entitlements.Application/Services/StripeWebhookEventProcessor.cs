using AstraFlow.Mediator;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Billing.ProcessStripeWebhook;
using Entitlements.Application.Commands.Billing.ProcessStripeWebhook.SubHandlers;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Services;

/// <summary>
/// Defines utility methods and parameters for the Stripe Webhook Event Processor component within the identity, billing, or system layers.
/// </summary>
public sealed class StripeWebhookEventProcessor(
    IStripeEventLogRepository stripeEventLogRepo,
    IEntitlementsUnitOfWork unitOfWork,
    ISender mediator,
    ILogger<StripeWebhookEventProcessor> logger,
    IRlsElevationScope? rlsElevation = null
) : IStripeWebhookEventProcessor
{
    public async Task<Result> ProcessAsync(
        WebhookVerificationResult verification,
        StripeEventLog eventLog,
        CancellationToken ct = default
    )
    {
        using var _ = rlsElevation?.Begin(
            RlsElevationReason.WebhookIngress,
            "StripeWebhookEventProcessor.Process"
        );
        try
        {
            var result = verification.EventType switch
            {
                "checkout.session.completed" => await mediator.Send(
                    new ProcessStripeCheckoutCompletedCommand(verification),
                    ct
                ),
                "checkout.session.async_payment_succeeded" => await mediator.Send(
                    new ProcessStripeCheckoutCompletedCommand(verification),
                    ct
                ),
                "checkout.session.async_payment_failed" => await mediator.Send(
                    new ProcessCheckoutAsyncPaymentFailedCommand(verification),
                    ct
                ),
                "checkout.session.expired" => await mediator.Send(
                    new ProcessCheckoutExpiredCommand(verification),
                    ct
                ),
                "invoice.paid" => await mediator.Send(
                    new ProcessInvoicePaidCommand(verification),
                    ct
                ),
                "invoice.payment_failed" => await mediator.Send(
                    new ProcessPaymentFailedCommand(verification),
                    ct
                ),
                "customer.subscription.deleted" => await mediator.Send(
                    new ProcessSubscriptionDeletedCommand(verification),
                    ct
                ),
                "customer.subscription.updated" => await mediator.Send(
                    new ProcessSubscriptionUpdatedCommand(verification),
                    ct
                ),
                "customer.subscription.trial_will_end" => await mediator.Send(
                    new ProcessTrialWillEndCommand(verification),
                    ct
                ),
                "charge.refunded" => await mediator.Send(
                    new ProcessChargeRefundedCommand(verification),
                    ct
                ),
                "payment_intent.succeeded" => await mediator.Send(
                    new ProcessPaymentIntentSucceededCommand(verification),
                    ct
                ),
                _ => HandleUnknownEvent(verification),
            };

            eventLog.Status = ResolveEventStatus(verification.EventType, result);
            eventLog.ErrorMessage = result.IsFailure ? SanitizeFailure(result.Error.Message) : null;
            eventLog.ProcessedAt = DateTime.UtcNow;
            stripeEventLogRepo.Update(eventLog);
            await unitOfWork.SaveChangesAsync(ct);

            return result;
        }
        catch (Exception ex)
        {
            eventLog.Status = "Failed";
            eventLog.ErrorMessage = SanitizeFailure(ex.Message);
            eventLog.ProcessedAt = DateTime.UtcNow;
            stripeEventLogRepo.Update(eventLog);
            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (Exception saveEx)
            {
                logger.LogError(
                    saveEx,
                    "Failed to persist Stripe event failure state for {EventId}",
                    verification.EventId
                );
            }

            logger.LogError(
                ex,
                "Unhandled error processing Stripe webhook {EventType} (EventId: {EventId}): {Message}",
                verification.EventType,
                verification.EventId,
                ex.Message
            );
            return Result.Failure(
                Error.Problem(
                    "Webhook.ProcessingFailed",
                    "Stripe webhook processing failed; retry is required."
                )
            );
        }
    }

    private Result HandleUnknownEvent(WebhookVerificationResult verification)
    {
        logger.LogDebug(
            "Ignoring unhandled Stripe event type: {EventType} (EventId: {EventId})",
            verification.EventType,
            verification.EventId
        );
        return Result.Success();
    }

    private static string ResolveEventStatus(string eventType, Result result)
    {
        if (!result.IsFailure)
            return IsSupportedStripeEvent(eventType) ? "Completed" : "Ignored";

        return result.Error.Code switch
        {
            "Billing.DirectCheckoutFulfillmentFailed" => "RequiresReview",
            "Billing.DirectCheckoutRecoveryPending" => "RecoveryPending",
            "Billing.DirectCheckoutAlreadyProcessing" => "RecoveryPending",
            _ => "Failed",
        };
    }

    private static bool IsSupportedStripeEvent(string eventType) =>
        eventType
            is "checkout.session.completed"
                or "checkout.session.async_payment_succeeded"
                or "checkout.session.async_payment_failed"
                or "checkout.session.expired"
                or "invoice.paid"
                or "invoice.payment_failed"
                or "customer.subscription.deleted"
                or "customer.subscription.updated"
                or "customer.subscription.trial_will_end"
                or "charge.refunded"
                or "payment_intent.succeeded";

    private static string SanitizeFailure(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return "Processing failed.";

        var sanitized = message.Replace("\r", " ").Replace("\n", " ").Trim();

        return sanitized.Length <= 500 ? sanitized : sanitized[..500];
    }
}
