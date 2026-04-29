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
/// Handles incoming PayPal webhook events.
///
/// Supported events:
/// - BILLING.SUBSCRIPTION.ACTIVATED   → Activate subscription
/// - BILLING.SUBSCRIPTION.CANCELLED   → Cancel subscription
/// - BILLING.SUBSCRIPTION.SUSPENDED   → Suspend subscription (payment failure)
/// - PAYMENT.SALE.COMPLETED           → Record successful payment
/// - PAYMENT.SALE.REFUNDED            → Record refund
/// - CHECKOUT.ORDER.APPROVED          → Activate one-time (lifetime) subscription
/// </summary>
public sealed class ProcessPayPalWebhookCommandHandler : ICommandHandler<ProcessPayPalWebhookCommand>
{
    private readonly IServiceProvider _services;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IPaymentTransactionRepository _transactionRepo;
    private readonly IInvoiceRepository _invoiceRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IPublisher _publisher;
    private readonly IFeatureCache _featureCache;
    private readonly ILogger<ProcessPayPalWebhookCommandHandler> _logger;

    public ProcessPayPalWebhookCommandHandler(
        IServiceProvider services,
        ISubscriptionRepository subscriptionRepo,
        IPaymentTransactionRepository transactionRepo,
        IInvoiceRepository invoiceRepo,
        IEntitlementsUnitOfWork unitOfWork,
        IPublisher publisher,
        IFeatureCache featureCache,
        ILogger<ProcessPayPalWebhookCommandHandler> logger)
    {
        _services = services;
        _subscriptionRepo = subscriptionRepo;
        _transactionRepo = transactionRepo;
        _invoiceRepo = invoiceRepo;
        _unitOfWork = unitOfWork;
        _publisher = publisher;
        _featureCache = featureCache;
        _logger = logger;
    }

    public async Task<Result> Handle(ProcessPayPalWebhookCommand request, CancellationToken ct)
    {
        // Step 1: Verify webhook signature via PayPal API
        var gateway = _services.GetRequiredKeyedService<IPaymentGateway>("PayPal");
        var verification = await gateway.VerifyWebhookAsync(
            request.Payload, request.SignatureHeaders, ct);

        if (!verification.IsValid)
        {
            _logger.LogWarning("PayPal webhook signature verification failed");
            return Result.Failure(Error.Validation("Webhook.Error", "Invalid PayPal webhook signature"));
        }

        _logger.LogInformation(
            "Processing PayPal webhook: {EventType} ({EventId})",
            verification.EventType, verification.EventId);

        // Step 2: Route to the appropriate handler based on event type
        return verification.EventType switch
        {
            "BILLING.SUBSCRIPTION.ACTIVATED" => await HandleSubscriptionActivated(verification, ct),
            "BILLING.SUBSCRIPTION.CANCELLED" => await HandleSubscriptionCancelled(verification, ct),
            "BILLING.SUBSCRIPTION.SUSPENDED" => await HandleSubscriptionSuspended(verification, ct),
            "PAYMENT.SALE.COMPLETED" => await HandlePaymentCompleted(verification, ct),
            "PAYMENT.SALE.REFUNDED" => await HandlePaymentRefunded(verification, ct),
            "CHECKOUT.ORDER.APPROVED" => await HandleOrderApproved(verification, ct),
            _ => HandleUnknownEvent(verification),
        };
    }

    private async Task<Result> HandleSubscriptionActivated(WebhookVerificationResult evt, CancellationToken ct)
    {
        var subId = ExtractSubscriptionId(evt);
        if (subId is null) return Result.Failure(Error.Validation("Webhook.Error", "Missing subscription ID in PayPal event metadata"));

        var subscription = await _subscriptionRepo.GetByIdAsync(subId.Value, ct);
        if (subscription is null)
        {
            _logger.LogWarning("PayPal subscription activated but no matching subscription found: {SubId}", subId);
            return Result.Success(); // Acknowledge to prevent retries
        }

        // Update gateway IDs
        subscription.GatewayCustomerId = evt.Metadata.GetValueOrDefault("paypal_payer_id", subscription.GatewayCustomerId ?? "");
        subscription.GatewaySubscriptionId = evt.Metadata.GetValueOrDefault("paypal_subscription_id", subscription.GatewaySubscriptionId ?? "");
        subscription.PaymentGateway = PaymentGatewayType.PayPal;

        // Activate subscription
        if (subscription.Status == SubscriptionStatus.PendingPayment)
        {
            subscription.Status = SubscriptionStatus.Active;
            subscription.IsActive = true;
            subscription.ConcurrencyStamp = Guid.NewGuid();
        }

        await _unitOfWork.SaveChangesAsync(ct);
        _featureCache.InvalidateTenant(subscription.TenantId);

        _logger.LogInformation(
            "PayPal subscription {SubId} activated for Tenant {TenantId}",
            subId, subscription.TenantId);

        return Result.Success();
    }

    private async Task<Result> HandleSubscriptionCancelled(WebhookVerificationResult evt, CancellationToken ct)
    {
        var paypalSubId = evt.Metadata.GetValueOrDefault("paypal_subscription_id", "");
        if (string.IsNullOrEmpty(paypalSubId)) return Result.Success();

        var subscription = await _subscriptionRepo.GetByGatewaySubscriptionIdAsync(paypalSubId, ct);
        if (subscription is null)
        {
            _logger.LogWarning("PayPal cancellation for unknown subscription: {PayPalSubId}", paypalSubId);
            return Result.Success();
        }

        subscription.Status = SubscriptionStatus.Canceled;
        subscription.IsActive = false;
        subscription.ConcurrencyStamp = Guid.NewGuid();

        await _unitOfWork.SaveChangesAsync(ct);
        _featureCache.InvalidateTenant(subscription.TenantId);

        _logger.LogInformation(
            "PayPal subscription cancelled for Tenant {TenantId}", subscription.TenantId);

        return Result.Success();
    }

    private async Task<Result> HandleSubscriptionSuspended(WebhookVerificationResult evt, CancellationToken ct)
    {
        var paypalSubId = evt.Metadata.GetValueOrDefault("paypal_subscription_id", "");
        if (string.IsNullOrEmpty(paypalSubId)) return Result.Success();

        var subscription = await _subscriptionRepo.GetByGatewaySubscriptionIdAsync(paypalSubId, ct);
        if (subscription is null) return Result.Success();

        subscription.Status = SubscriptionStatus.PastDue;
        subscription.GracePeriodEndsAt = DateTime.UtcNow.AddDays(7);
        subscription.ConcurrencyStamp = Guid.NewGuid();

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "PayPal subscription suspended (PastDue) for Tenant {TenantId}", subscription.TenantId);

        return Result.Success();
    }

    private async Task<Result> HandlePaymentCompleted(WebhookVerificationResult evt, CancellationToken ct)
    {
        var subId = ExtractSubscriptionId(evt);
        var amountStr = evt.Metadata.GetValueOrDefault("amount", "0");
        decimal.TryParse(amountStr, out var amount);
        var currency = evt.Metadata.GetValueOrDefault("currency", "USD");

        // Record payment transaction
        var transaction = new PaymentTransaction
        {
            TenantId = subId.HasValue ? (await _subscriptionRepo.GetByIdAsync(subId.Value, ct))?.TenantId ?? Guid.Empty : Guid.Empty,
            Gateway = PaymentGatewayType.PayPal,
            GatewayTransactionId = evt.EventId,
            GatewayCustomerId = evt.Metadata.GetValueOrDefault("paypal_payer_id"),
            Amount = amount,
            Currency = Enum.TryParse<Currency>(currency, true, out var curr) ? curr : Currency.USD,
            Status = TransactionStatus.Succeeded,
            ProcessedAt = DateTime.UtcNow,
        };

        await _transactionRepo.AddAsync(transaction, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "PayPal payment completed: {Amount} {Currency}, Transaction {TxId}",
            amount, currency, evt.EventId);

        return Result.Success();
    }

    private async Task<Result> HandlePaymentRefunded(WebhookVerificationResult evt, CancellationToken ct)
    {
        var transaction = new PaymentTransaction
        {
            TenantId = Guid.Empty,
            Gateway = PaymentGatewayType.PayPal,
            GatewayTransactionId = evt.EventId,
            GatewayCustomerId = evt.Metadata.GetValueOrDefault("paypal_payer_id"),
            Amount = 0,
            Status = TransactionStatus.Refunded,
            RefundedAt = DateTime.UtcNow,
            ProcessedAt = DateTime.UtcNow,
        };

        await _transactionRepo.AddAsync(transaction, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation("PayPal refund recorded: {EventId}", evt.EventId);

        return Result.Success();
    }

    private async Task<Result> HandleOrderApproved(WebhookVerificationResult evt, CancellationToken ct)
    {
        // One-time (lifetime) payment via Orders API
        var subId = ExtractSubscriptionId(evt);
        if (subId is null) return Result.Success();

        var subscription = await _subscriptionRepo.GetByIdAsync(subId.Value, ct);
        if (subscription is null) return Result.Success();

        subscription.GatewayCustomerId = evt.Metadata.GetValueOrDefault("paypal_payer_id", "");
        subscription.PaymentGateway = PaymentGatewayType.PayPal;
        subscription.Status = SubscriptionStatus.Active;
        subscription.IsActive = true;
        subscription.ConcurrencyStamp = Guid.NewGuid();

        await _unitOfWork.SaveChangesAsync(ct);
        _featureCache.InvalidateTenant(subscription.TenantId);

        _logger.LogInformation(
            "PayPal order approved — lifetime subscription {SubId} activated", subId);

        return Result.Success();
    }

    private Result HandleUnknownEvent(WebhookVerificationResult evt)
    {
        _logger.LogDebug(
            "Ignoring unhandled PayPal event type: {EventType}", evt.EventType);
        return Result.Success();
    }

    private Guid? ExtractSubscriptionId(WebhookVerificationResult evt)
    {
        var metaKey = evt.Metadata.Keys.FirstOrDefault(k => k.EndsWith("_user_sub_id"));
        if (metaKey is not null && Guid.TryParse(evt.Metadata[metaKey], out var subId))
            return subId;

        if (evt.Metadata.TryGetValue("merchant_order_id", out var merchantOrderId) &&
            Guid.TryParse(merchantOrderId, out var subId2))
            return subId2;

        return null;
    }
}
