using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Entitlements.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Billing.ProcessPayPalWebhook;

/// <summary>
/// Handles incoming PayPal webhook events.
/// Responsibilities of THIS handler:
///   1. Verify PayPal webhook signature strictly against platform credentials
///   2. Check durable EventId + transaction idempotency before side effects
///   3. Route event type to orchestrator methods
/// </summary>
public sealed partial class ProcessPayPalWebhookCommandHandler
    : IRequestHandler<ProcessPayPalWebhookCommand, Result>
{
    private const string PlatformTenantScope = "platform";
    private const string IdempotencyOperationName = "PayPalWebhook";

    private readonly IPaymentGateway _payPalGateway;
    private readonly IWebhookOrchestrator _orchestrator;
    private readonly ITenantPaymentGatewayContext _tenantGatewayContext;
    private readonly ILogger<ProcessPayPalWebhookCommandHandler> _logger;
    private readonly IRlsElevationScope? _rlsElevation;
    private readonly IDurableIdempotencyReceiptStore? _receiptStore;
    private readonly ICacheService? _cache;

    public ProcessPayPalWebhookCommandHandler(
        [FromKeyedServices("PayPal")] IPaymentGateway payPalGateway,
        IWebhookOrchestrator orchestrator,
        ITenantPaymentGatewayContext tenantGatewayContext,
        IIdEncryptionService encryptionService,
        ILogger<ProcessPayPalWebhookCommandHandler> logger,
        IRlsElevationScope? rlsElevation = null,
        IDurableIdempotencyReceiptStore? receiptStore = null,
        ICacheService? cache = null
    )
    {
        _payPalGateway = payPalGateway;
        _orchestrator = orchestrator;
        _tenantGatewayContext = tenantGatewayContext;
        _ = encryptionService;
        _logger = logger;
        _rlsElevation = rlsElevation;
        _receiptStore = receiptStore;
        _cache = cache;
    }

    public async Task<Result> Handle(ProcessPayPalWebhookCommand request, CancellationToken ct)
    {
        // Flow A (tenant platform subscriptions) must always verify against platform PayPal
        // credentials. Never let payload-supplied custom_id values override gateway secrets.
        WebhookVerificationResult verification;
        try
        {
            _tenantGatewayContext.Clear();
            verification = await _payPalGateway.VerifyWebhookAsync(
                request.Payload,
                request.SignatureHeaders,
                ct
            );
        }
        finally
        {
            _tenantGatewayContext.Clear();
        }

        if (!verification.IsValid)
        {
            _logger.LogWarning("PayPal webhook signature verification failed");
            return Result.Failure(
                Error.Validation("Webhook.Error", "Invalid PayPal webhook signature")
            );
        }

        if (string.IsNullOrWhiteSpace(verification.EventId))
        {
            return Result.Failure(
                Error.Validation(
                    "Webhook.InvalidEvent",
                    "Verified PayPal webhook did not contain an event ID."
                )
            );
        }

        _logger.LogInformation(
            "Processing PayPal webhook: {EventType} ({EventId})",
            verification.EventType,
            verification.EventId
        );

        var eventKeyHash = ComputeEventKeyHash(verification.EventId);
        using var _ = _rlsElevation?.Begin(
            RlsElevationReason.WebhookIngress,
            "ProcessPayPalWebhookCommandHandler.Handle"
        );
        var receiptStore = _receiptStore;
        var cache = _cache;

        if (
            await IsDuplicateEventAsync(verification.EventId, eventKeyHash, receiptStore, cache, ct)
        )
            return Result.Success();

        var lockKey = $"paypal:webhook:lock:{eventKeyHash}";
        var lockAcquired =
            cache is null
            || await cache.TryAddAsync(lockKey, "Processing", TimeSpan.FromMinutes(5), ct);
        if (!lockAcquired)
        {
            _logger.LogWarning(
                "Concurrent duplicate PayPal webhook is already processing. EventId={EventId}",
                verification.EventId
            );
            return Error.Problem(
                "Webhook.EventAlreadyProcessing",
                "PayPal event is already being processed; retry later."
            );
        }

        try
        {
            var result = verification.EventType switch
            {
                "BILLING.SUBSCRIPTION.ACTIVATED" => await HandleSubscriptionActivated(
                    verification,
                    ct
                ),
                "BILLING.SUBSCRIPTION.CANCELLED" =>
                    await _orchestrator.CancelTenantSubscriptionAsync(
                        verification.Metadata.GetValueOrDefault("paypal_subscription_id", ""),
                        ct
                    ),
                "BILLING.SUBSCRIPTION.SUSPENDED" =>
                    await _orchestrator.SuspendTenantSubscriptionAsync(
                        verification.Metadata.GetValueOrDefault("paypal_subscription_id", ""),
                        graceDays: 7,
                        ct
                    ),
                "PAYMENT.SALE.COMPLETED" => await HandlePaymentCompleted(verification, ct),
                "PAYMENT.SALE.REFUNDED" => await HandleSaleRefunded(verification, ct),
                "CHECKOUT.ORDER.APPROVED" => await HandleOrderApproved(verification, ct),
                _ => HandleUnknownEvent(verification),
            };

            if (result.IsSuccess)
                await RecordProcessedEventAsync(eventKeyHash, receiptStore, cache, ct);

            return result;
        }
        finally
        {
            if (cache is not null)
                await cache.RemoveAsync(lockKey, ct);
        }
    }
}
