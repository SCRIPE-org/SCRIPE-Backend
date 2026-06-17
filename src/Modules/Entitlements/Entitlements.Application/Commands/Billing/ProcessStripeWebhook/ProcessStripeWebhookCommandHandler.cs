using System;
using System.Threading;
using System.Threading.Tasks;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Billing.ProcessStripeWebhook.SubHandlers;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook;

/// <summary>
/// Handles incoming Stripe webhook events. Verification and idempotency gate.
/// Dispatches specific event handling logic via AstraFlow Mediator to keep sub-handlers isolated.
/// </summary>
public sealed class ProcessStripeWebhookCommandHandler : IRequestHandler<ProcessStripeWebhookCommand, Result>
{
    private readonly IPaymentGateway _paymentGateway;
    private readonly IStripeEventLogRepository _stripeEventLogRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ISender _mediator;
    private readonly ILogger<ProcessStripeWebhookCommandHandler> _logger;

    public ProcessStripeWebhookCommandHandler(
        IPaymentGateway paymentGateway,
        IStripeEventLogRepository stripeEventLogRepo,
        IEntitlementsUnitOfWork unitOfWork,
        ISender mediator,
        ILogger<ProcessStripeWebhookCommandHandler> logger)
    {
        _paymentGateway = paymentGateway;
        _stripeEventLogRepo = stripeEventLogRepo;
        _unitOfWork = unitOfWork;
        _mediator = mediator;
        _logger = logger;
    }

    public async Task<Result> Handle(ProcessStripeWebhookCommand request, CancellationToken ct)
    {
        var verification = await _paymentGateway.VerifyWebhookAsync(
            request.Payload, request.SignatureHeader, ct);

        if (!verification.IsValid)
        {
            _logger.LogWarning("Stripe webhook signature verification failed");
            return Result.Failure(Error.Validation(
                "Webhook.InvalidSignature",
                "Invalid webhook signature"));
        }

        var eventRegistration = await TryRegisterStripeEventAsync(verification, ct);
        if (eventRegistration.Status == StripeEventRegistrationStatus.DuplicateTerminal)
            return Result.Success();

        if (eventRegistration.Status == StripeEventRegistrationStatus.AlreadyProcessing)
            return Error.Problem(
                "Webhook.EventAlreadyProcessing",
                "Stripe event is already being processed; retry later.");

        var eventLog = eventRegistration.EventLog!;

        _logger.LogInformation(
            "Stripe webhook received: {EventType} (EventId: {EventId})",
            verification.EventType, verification.EventId);

        try
        {
            var result = verification.EventType switch
            {
                "checkout.session.completed" =>
                    await _mediator.Send(new ProcessStripeCheckoutCompletedCommand(verification), ct),
                "checkout.session.async_payment_succeeded" =>
                    await _mediator.Send(new ProcessStripeCheckoutCompletedCommand(verification), ct),
                "checkout.session.async_payment_failed" =>
                    await _mediator.Send(new ProcessCheckoutAsyncPaymentFailedCommand(verification), ct),
                "checkout.session.expired" =>
                    await _mediator.Send(new ProcessCheckoutExpiredCommand(verification), ct),
                "invoice.paid" =>
                    await _mediator.Send(new ProcessInvoicePaidCommand(verification), ct),
                "invoice.payment_failed" =>
                    await _mediator.Send(new ProcessPaymentFailedCommand(verification), ct),
                "customer.subscription.deleted" =>
                    await _mediator.Send(new ProcessSubscriptionDeletedCommand(verification), ct),
                "customer.subscription.updated" =>
                    await _mediator.Send(new ProcessSubscriptionUpdatedCommand(verification), ct),
                "customer.subscription.trial_will_end" =>
                    await _mediator.Send(new ProcessTrialWillEndCommand(verification), ct),
                "charge.refunded" =>
                    await _mediator.Send(new ProcessChargeRefundedCommand(verification), ct),
                "payment_intent.succeeded" =>
                    await _mediator.Send(new ProcessPaymentIntentSucceededCommand(verification), ct),
                _ => HandleUnknownEvent(verification)
            };

            eventLog.Status = ResolveEventStatus(verification.EventType, result);
            eventLog.ErrorMessage = result.IsFailure ? SanitizeFailure(result.Error.Message) : null;
            eventLog.ProcessedAt = DateTime.UtcNow;
            _stripeEventLogRepo.Update(eventLog);
            await _unitOfWork.SaveChangesAsync(ct);

            return result;
        }
        catch (Exception ex)
        {
            eventLog.Status = "Failed";
            eventLog.ErrorMessage = SanitizeFailure(ex.Message);
            eventLog.ProcessedAt = DateTime.UtcNow;
            _stripeEventLogRepo.Update(eventLog);
            try { await _unitOfWork.SaveChangesAsync(ct); }
            catch (Exception saveEx)
            {
                _logger.LogError(saveEx,
                    "Failed to persist Stripe event failure state for {EventId}",
                    verification.EventId);
            }

            _logger.LogError(ex,
                "Unhandled error processing Stripe webhook {EventType} (EventId: {EventId}): {Message}",
                verification.EventType, verification.EventId, ex.Message);
            return Result.Failure(Error.Problem(
                "Webhook.ProcessingFailed",
                "Stripe webhook processing failed; retry is required."));
        }
    }

    private Result HandleUnknownEvent(WebhookVerificationResult verification)
    {
        _logger.LogDebug(
            "Ignoring unhandled Stripe event type: {EventType} (EventId: {EventId})",
            verification.EventType, verification.EventId);
        return Result.Success();
    }

    private async Task<StripeEventRegistration> TryRegisterStripeEventAsync(
        WebhookVerificationResult verification,
        CancellationToken ct)
    {
        var existing = await _stripeEventLogRepo.GetByEventIdAsync(verification.EventId, ct);
        if (existing is not null)
        {
            if (string.Equals(existing.Status, "Failed", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(existing.Status, "RecoveryPending", StringComparison.OrdinalIgnoreCase) ||
                IsStaleProcessingEvent(existing))
            {
                var previousStatus = existing.Status;
                existing.Status = "Processing";
                existing.ErrorMessage = null;
                existing.ProcessedAt = DateTime.UtcNow;
                _stripeEventLogRepo.Update(existing);
                await _unitOfWork.SaveChangesAsync(ct);

                _logger.LogWarning(
                    "Retrying Stripe event. EventId={EventId}, PreviousStatus={Status}",
                    verification.EventId, previousStatus);
                return StripeEventRegistration.Accepted(existing);
            }

            if (string.Equals(existing.Status, "Processing", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning(
                    "Duplicate Stripe event is already processing. EventId={EventId}",
                    verification.EventId);
                return StripeEventRegistration.AlreadyProcessing();
            }

            _logger.LogInformation(
                "Duplicate Stripe event skipped. EventId={EventId}, Status={Status}",
                verification.EventId, existing.Status);
            return StripeEventRegistration.DuplicateTerminal();
        }

        var eventLog = new StripeEventLog
        {
            Id = Guid.NewGuid(),
            StripeEventId = verification.EventId,
            EventType = verification.EventType,
            Status = "Processing",
            ProcessedAt = DateTime.UtcNow,
            IsActive = true,
        };

        try
        {
            await _stripeEventLogRepo.AddAsync(eventLog, ct);
            await _unitOfWork.SaveChangesAsync(ct);
            return StripeEventRegistration.Accepted(eventLog);
        }
        catch (Exception ex)
        {
            try
            {
                existing = await _stripeEventLogRepo.GetByEventIdAsync(verification.EventId, ct);
                if (existing is not null)
                {
                    if (string.Equals(existing.Status, "Processing", StringComparison.OrdinalIgnoreCase))
                    {
                        _logger.LogWarning(
                            "Concurrent duplicate Stripe event is already processing. EventId={EventId}",
                            verification.EventId);
                        return StripeEventRegistration.AlreadyProcessing();
                    }

                    _logger.LogInformation(
                        "Concurrent duplicate Stripe event skipped. EventId={EventId}, Status={Status}",
                        verification.EventId, existing.Status);
                    return StripeEventRegistration.DuplicateTerminal();
                }
            }
            catch
            {
                // Preserve the original persistence failure below.
            }

            _logger.LogError(ex,
                "Failed to durably register Stripe event before side effects. EventId={EventId}",
                verification.EventId);
            throw;
        }
    }

    private static bool IsSupportedStripeEvent(string eventType) =>
        eventType is
            "checkout.session.completed" or
            "checkout.session.async_payment_succeeded" or
            "checkout.session.async_payment_failed" or
            "checkout.session.expired" or
            "invoice.paid" or
            "invoice.payment_failed" or
            "customer.subscription.deleted" or
            "customer.subscription.updated" or
            "customer.subscription.trial_will_end" or
            "charge.refunded" or
            "payment_intent.succeeded";

    private static string ResolveEventStatus(string eventType, Result result)
    {
        if (!result.IsFailure)
            return IsSupportedStripeEvent(eventType) ? "Completed" : "Ignored";

        return result.Error.Code switch
        {
            "Billing.DirectCheckoutFulfillmentFailed" => "RequiresReview",
            "Billing.DirectCheckoutRecoveryPending" => "RecoveryPending",
            _ => "Failed",
        };
    }

    private static bool IsStaleProcessingEvent(StripeEventLog existing) =>
        string.Equals(existing.Status, "Processing", StringComparison.OrdinalIgnoreCase) &&
        existing.ProcessedAt < DateTime.UtcNow.AddMinutes(-5);

    private enum StripeEventRegistrationStatus
    {
        Accepted = 1,
        DuplicateTerminal = 2,
        AlreadyProcessing = 3,
    }

    private sealed record StripeEventRegistration(
        StripeEventRegistrationStatus Status,
        StripeEventLog? EventLog)
    {
        public static StripeEventRegistration Accepted(StripeEventLog eventLog) =>
            new(StripeEventRegistrationStatus.Accepted, eventLog);

        public static StripeEventRegistration DuplicateTerminal() =>
            new(StripeEventRegistrationStatus.DuplicateTerminal, null);

        public static StripeEventRegistration AlreadyProcessing() =>
            new(StripeEventRegistrationStatus.AlreadyProcessing, null);
    }

    private static string SanitizeFailure(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return "Processing failed.";

        var sanitized = message
            .Replace("\r", " ")
            .Replace("\n", " ")
            .Trim();

        return sanitized.Length <= 500 ? sanitized : sanitized[..500];
    }
}
