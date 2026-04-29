using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Billing;

/// <summary>
/// Handles incoming Paymob transaction callbacks.
///
/// Paymob event mapping:
/// - paymob.transaction.success  → Activate subscription, record payment
/// - paymob.transaction.failed   → Record failed payment
/// - paymob.transaction.refunded → Record refund
/// - paymob.transaction.voided   → Record voided transaction
///
/// NOTE: Paymob does not manage subscriptions — our background jobs handle
/// recurring billing using saved card tokens from the initial payment.
/// </summary>
public sealed class ProcessPaymobWebhookCommandHandler : ICommandHandler<ProcessPaymobWebhookCommand>
{
    private readonly IServiceProvider _services;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IPaymentTransactionRepository _transactionRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly ILogger<ProcessPaymobWebhookCommandHandler> _logger;

    public ProcessPaymobWebhookCommandHandler(
        IServiceProvider services,
        ISubscriptionRepository subscriptionRepo,
        IPaymentTransactionRepository transactionRepo,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        ILogger<ProcessPaymobWebhookCommandHandler> logger)
    {
        _services = services;
        _subscriptionRepo = subscriptionRepo;
        _transactionRepo = transactionRepo;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _logger = logger;
    }

    public async Task<Result> Handle(ProcessPaymobWebhookCommand request, CancellationToken ct)
    {
        // Step 1: Verify HMAC signature
        var gateway = _services.GetRequiredKeyedService<IPaymentGateway>("Paymob");
        var verification = await gateway.VerifyWebhookAsync(
            request.Payload, request.HmacSignature, ct);

        if (!verification.IsValid)
        {
            _logger.LogWarning("Paymob webhook HMAC verification failed");
            return Result.Failure(Error.Validation("Webhook.Error", "Invalid Paymob webhook signature"));
        }

        _logger.LogInformation(
            "Processing Paymob webhook: {EventType} (Transaction {TransactionId})",
            verification.EventType, verification.EventId);

        // Step 2: Route based on event type
        return verification.EventType switch
        {
            "paymob.transaction.success" => await HandleTransactionSuccess(verification, ct),
            "paymob.transaction.failed" => await HandleTransactionFailed(verification, ct),
            "paymob.transaction.refunded" => await HandleTransactionRefunded(verification, ct),
            "paymob.transaction.voided" => await HandleTransactionVoided(verification, ct),
            _ => HandleUnknownEvent(verification),
        };
    }

    private async Task<Result> HandleTransactionSuccess(WebhookVerificationResult evt, CancellationToken ct)
    {
        var merchantOrderId = evt.Metadata.GetValueOrDefault("merchant_order_id", "");
        var amountCentsStr = evt.Metadata.GetValueOrDefault("amount_cents", "0");
        long.TryParse(amountCentsStr, out var amountCents);
        var amount = amountCents / 100m;
        var currency = evt.Metadata.GetValueOrDefault("currency", "EGP");

        // Find subscription by merchant_order_id (our subscription ID)
        TenantSubscription? subscription = null;
        if (Guid.TryParse(merchantOrderId, out var subId))
        {
            subscription = await _subscriptionRepo.GetByIdAsync(subId, ct);
        }

        // Record payment transaction
        var transaction = new PaymentTransaction
        {
            TenantId = subscription?.TenantId ?? Guid.Empty,
            Gateway = PaymentGatewayType.Paymob,
            GatewayTransactionId = evt.EventId,
            Amount = amount,
            Currency = Enum.TryParse<Currency>(currency, true, out var curr) ? curr : Currency.USD,
            Status = TransactionStatus.Succeeded,
            ProcessedAt = DateTime.UtcNow,
            GatewayResponse = evt.RawJson?.Length > 4000
                ? evt.RawJson[..4000] : evt.RawJson,
        };

        await _transactionRepo.AddAsync(transaction, ct);

        // Activate subscription if pending
        if (subscription is not null && subscription.Status == SubscriptionStatus.PendingPayment)
        {
            subscription.Status = SubscriptionStatus.Active;
            subscription.IsActive = true;
            subscription.PaymentGateway = PaymentGatewayType.Paymob;
            subscription.GatewayCustomerId = evt.Metadata.GetValueOrDefault("paymob_card_token", "");
            subscription.GatewaySubscriptionId = evt.Metadata.GetValueOrDefault("paymob_order_id", "");
            subscription.ConcurrencyStamp = Guid.NewGuid();

            _featureCache.InvalidateTenant(subscription.TenantId);

            _logger.LogInformation(
                "Paymob payment succeeded — subscription {SubId} activated for Tenant {TenantId}",
                subscription.Id, subscription.TenantId);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Paymob payment recorded: {Amount} {Currency}, Transaction {TxId}",
            amount, currency, evt.EventId);

        return Result.Success();
    }

    private async Task<Result> HandleTransactionFailed(WebhookVerificationResult evt, CancellationToken ct)
    {
        var amountCentsStr = evt.Metadata.GetValueOrDefault("amount_cents", "0");
        long.TryParse(amountCentsStr, out var amountCents);
        var amount = amountCents / 100m;

        var transaction = new PaymentTransaction
        {
            TenantId = Guid.Empty,
            Gateway = PaymentGatewayType.Paymob,
            GatewayTransactionId = evt.EventId,
            Amount = amount,
            Status = TransactionStatus.Failed,
            FailureReason = "Payment declined by Paymob",
            ProcessedAt = DateTime.UtcNow,
        };

        await _transactionRepo.AddAsync(transaction, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogWarning("Paymob payment failed: Transaction {TxId}", evt.EventId);

        return Result.Success();
    }

    private async Task<Result> HandleTransactionRefunded(WebhookVerificationResult evt, CancellationToken ct)
    {
        var transaction = new PaymentTransaction
        {
            TenantId = Guid.Empty,
            Gateway = PaymentGatewayType.Paymob,
            GatewayTransactionId = evt.EventId,
            Amount = 0,
            Status = TransactionStatus.Refunded,
            RefundedAt = DateTime.UtcNow,
            ProcessedAt = DateTime.UtcNow,
        };

        await _transactionRepo.AddAsync(transaction, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation("Paymob refund recorded: {EventId}", evt.EventId);

        return Result.Success();
    }

    private async Task<Result> HandleTransactionVoided(WebhookVerificationResult evt, CancellationToken ct)
    {
        var transaction = new PaymentTransaction
        {
            TenantId = Guid.Empty,
            Gateway = PaymentGatewayType.Paymob,
            GatewayTransactionId = evt.EventId,
            Amount = 0,
            Status = TransactionStatus.Failed,
            FailureReason = "Transaction voided by Paymob",
            ProcessedAt = DateTime.UtcNow,
        };

        await _transactionRepo.AddAsync(transaction, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation("Paymob transaction voided: {EventId}", evt.EventId);

        return Result.Success();
    }

    private Result HandleUnknownEvent(WebhookVerificationResult evt)
    {
        _logger.LogDebug(
            "Ignoring unhandled Paymob event type: {EventType}", evt.EventType);
        return Result.Success();
    }
}
