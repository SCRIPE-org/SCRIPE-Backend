using System;
using System.Threading;
using System.Threading.Tasks;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.RowLevelSecurity;
using Core.Domain.Enums;
using Core.Domain.RowLevelSecurity;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook;

/// <summary>
/// Handles incoming Stripe webhook events. Verification and idempotency gate.
/// Dispatches specific event handling logic via AstraFlow Mediator to keep sub-handlers isolated.
/// </summary>
public sealed class ProcessStripeWebhookCommandHandler
    : IRequestHandler<ProcessStripeWebhookCommand, Result>
{
    private readonly IPaymentGatewayResolver _paymentGatewayResolver;
    private readonly IStripeEventLogRepository _stripeEventLogRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IStripeWebhookEventProcessor _processor;
    private readonly ILogger<ProcessStripeWebhookCommandHandler> _logger;
    private readonly IRlsElevationScope? _rlsElevation;

    public ProcessStripeWebhookCommandHandler(
        IPaymentGatewayResolver paymentGatewayResolver,
        IStripeEventLogRepository stripeEventLogRepo,
        IEntitlementsUnitOfWork unitOfWork,
        IStripeWebhookEventProcessor processor,
        ILogger<ProcessStripeWebhookCommandHandler> logger,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _paymentGatewayResolver = paymentGatewayResolver;
        _stripeEventLogRepo = stripeEventLogRepo;
        _unitOfWork = unitOfWork;
        _processor = processor;
        _logger = logger;
        _rlsElevation = rlsElevation;
    }

    public async Task<Result> Handle(ProcessStripeWebhookCommand request, CancellationToken ct)
    {
        var stripeGateway = _paymentGatewayResolver.Resolve(PaymentGatewayType.Stripe);
        var verification = await stripeGateway.VerifyWebhookAsync(
            request.Payload,
            request.SignatureHeader,
            ct
        );

        if (!verification.IsValid)
        {
            _logger.LogWarning("Stripe webhook signature verification failed");
            return Result.Failure(
                Error.Validation("Webhook.InvalidSignature", "Invalid webhook signature")
            );
        }

        using var _ = _rlsElevation?.Begin(
            RlsElevationReason.WebhookIngress,
            "ProcessStripeWebhookCommandHandler.Handle"
        );

        var eventRegistration = await TryRegisterStripeEventAsync(verification, ct);
        if (eventRegistration.Status == StripeEventRegistrationStatus.DuplicateTerminal)
            return Result.Success();

        if (eventRegistration.Status == StripeEventRegistrationStatus.AlreadyProcessing)
            return Error.Problem(
                "Webhook.EventAlreadyProcessing",
                "Stripe event is already being processed; retry later."
            );

        var eventLog = eventRegistration.EventLog!;

        _logger.LogInformation(
            "Stripe webhook received: {EventType} (EventId: {EventId})",
            verification.EventType,
            verification.EventId
        );

        return await _processor.ProcessAsync(verification, eventLog, ct);
    }

    private async Task<StripeEventRegistration> TryRegisterStripeEventAsync(
        WebhookVerificationResult verification,
        CancellationToken ct
    )
    {
        var existing = await _stripeEventLogRepo.GetByEventIdAsync(verification.EventId, ct);
        if (existing is not null)
        {
            if (
                string.Equals(existing.Status, "Failed", StringComparison.OrdinalIgnoreCase)
                || string.Equals(
                    existing.Status,
                    "RecoveryPending",
                    StringComparison.OrdinalIgnoreCase
                )
                || IsStaleProcessingEvent(existing)
            )
            {
                var previousStatus = existing.Status;
                var claimedAtUtc = DateTime.UtcNow;
                var safeMetadataJson = StripeWebhookSafeMetadata.Serialize(verification.Metadata);
                var claimed = await _stripeEventLogRepo.TryClaimForRetryAsync(
                    verification.EventId,
                    claimedAtUtc.AddMinutes(-5),
                    safeMetadataJson,
                    claimedAtUtc,
                    ct
                );
                if (!claimed)
                {
                    _logger.LogWarning(
                        "Concurrent Stripe retry claim was lost. EventId={EventId}",
                        verification.EventId
                    );
                    return StripeEventRegistration.AlreadyProcessing();
                }

                // Keep the tracked row aligned with the atomic update so the later terminal status
                // save writes the claimed attempt count and metadata instead of stale values.
                existing.Status = "Processing";
                existing.ErrorMessage = null;
                existing.SafeMetadataJson = safeMetadataJson;
                existing.AttemptCount = Math.Max(1, existing.AttemptCount) + 1;
                existing.ProcessedAt = claimedAtUtc;

                _logger.LogWarning(
                    "Retrying Stripe event. EventId={EventId}, PreviousStatus={Status}",
                    verification.EventId,
                    previousStatus
                );
                return StripeEventRegistration.Accepted(existing);
            }

            if (string.Equals(existing.Status, "Processing", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning(
                    "Duplicate Stripe event is already processing. EventId={EventId}",
                    verification.EventId
                );
                return StripeEventRegistration.AlreadyProcessing();
            }

            _logger.LogInformation(
                "Duplicate Stripe event skipped. EventId={EventId}, Status={Status}",
                verification.EventId,
                existing.Status
            );
            return StripeEventRegistration.DuplicateTerminal();
        }

        var eventLog = new StripeEventLog
        {
            Id = Guid.NewGuid(),
            StripeEventId = verification.EventId,
            EventType = verification.EventType,
            Status = "Processing",
            AttemptCount = 1,
            SafeMetadataJson = StripeWebhookSafeMetadata.Serialize(verification.Metadata),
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
                    if (
                        string.Equals(
                            existing.Status,
                            "Processing",
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                    {
                        _logger.LogWarning(
                            "Concurrent duplicate Stripe event is already processing. EventId={EventId}",
                            verification.EventId
                        );
                        return StripeEventRegistration.AlreadyProcessing();
                    }

                    _logger.LogInformation(
                        "Concurrent duplicate Stripe event skipped. EventId={EventId}, Status={Status}",
                        verification.EventId,
                        existing.Status
                    );
                    return StripeEventRegistration.DuplicateTerminal();
                }
            }
            catch
            {
                // Preserve the original persistence failure below.
            }

            _logger.LogError(
                ex,
                "Failed to durably register Stripe event before side effects. EventId={EventId}",
                verification.EventId
            );
            throw;
        }
    }

    private static bool IsStaleProcessingEvent(StripeEventLog existing) =>
        string.Equals(existing.Status, "Processing", StringComparison.OrdinalIgnoreCase)
        && existing.ProcessedAt < DateTime.UtcNow.AddMinutes(-5);

    private enum StripeEventRegistrationStatus
    {
        Accepted = 1,
        DuplicateTerminal = 2,
        AlreadyProcessing = 3,
    }

    private sealed record StripeEventRegistration(
        StripeEventRegistrationStatus Status,
        StripeEventLog? EventLog
    )
    {
        public static StripeEventRegistration Accepted(StripeEventLog eventLog) =>
            new(StripeEventRegistrationStatus.Accepted, eventLog);

        public static StripeEventRegistration DuplicateTerminal() =>
            new(StripeEventRegistrationStatus.DuplicateTerminal, null);

        public static StripeEventRegistration AlreadyProcessing() =>
            new(StripeEventRegistrationStatus.AlreadyProcessing, null);
    }
}
