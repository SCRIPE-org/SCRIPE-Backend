using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Application.Abstractions;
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
    private readonly ITenantPaymentGatewayContext _tenantGatewayContext;
    private readonly IIdEncryptionService _encryptionService;
    private readonly ILogger<ProcessPayPalWebhookCommandHandler> _logger;

    public ProcessPayPalWebhookCommandHandler(
        IServiceProvider services,
        ISubscriptionRepository subscriptionRepo,
        IPaymentTransactionRepository transactionRepo,
        IInvoiceRepository invoiceRepo,
        IEntitlementsUnitOfWork unitOfWork,
        IPublisher publisher,
        IFeatureCache featureCache,
        ITenantPaymentGatewayContext tenantGatewayContext,
        IIdEncryptionService encryptionService,
        ILogger<ProcessPayPalWebhookCommandHandler> logger)
    {
        _services = services;
        _subscriptionRepo = subscriptionRepo;
        _transactionRepo = transactionRepo;
        _invoiceRepo = invoiceRepo;
        _unitOfWork = unitOfWork;
        _publisher = publisher;
        _featureCache = featureCache;
        _tenantGatewayContext = tenantGatewayContext;
        _encryptionService = encryptionService;
        _logger = logger;
    }

    public async Task<Result> Handle(ProcessPayPalWebhookCommand request, CancellationToken ct)
    {
        // Step 0: Extract tenantId from PayPal custom_id for tenant-scoped verification.
        //         PayPal supports custom_id in orders and subscriptions — we embed tenantId there.
        var tenantId = ExtractTenantIdFromPayPalPayload(request.Payload);
        if (tenantId.HasValue)
        {
            var tenantGatewayRepo = _services.GetService<ITenantPaymentGatewayRepository>();
            if (tenantGatewayRepo is not null)
            {
                var tenantGateways = await tenantGatewayRepo.GetByTenantAsync(tenantId.Value, ct);
                var paypalGateway = tenantGateways.FirstOrDefault(g =>
                    g.Gateway == PaymentGatewayType.PayPal && g.IsEnabled);
                if (paypalGateway is not null)
                {
                    var apiKey = !string.IsNullOrEmpty(paypalGateway.EncryptedApiKey)
                        ? _encryptionService.DecryptString(paypalGateway.EncryptedApiKey) : "";
                    var secretKey = !string.IsNullOrEmpty(paypalGateway.EncryptedSecretKey)
                        ? _encryptionService.DecryptString(paypalGateway.EncryptedSecretKey) : "";
                    var webhookId = !string.IsNullOrEmpty(paypalGateway.EncryptedWebhookSecret)
                        ? _encryptionService.DecryptString(paypalGateway.EncryptedWebhookSecret) : "";

                    _tenantGatewayContext.SetOverride(
                        paypalGateway.Gateway, apiKey, secretKey, webhookId);
                    _logger.LogInformation(
                        "PayPal webhook: Using tenant-scoped credentials for Tenant {TenantId}",
                        tenantId.Value);
                }
            }
        }

        // Step 1: Verify webhook signature via PayPal API (uses tenant override if set)
        var gateway = _services.GetRequiredKeyedService<IPaymentGateway>("PayPal");
        var verification = await gateway.VerifyWebhookAsync(
            request.Payload, request.SignatureHeaders, ct);

        // Clean up tenant context after verification
        _tenantGatewayContext.Clear();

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

    /// <summary>
    /// Extracts tenantId from PayPal webhook payload.
    /// PayPal supports custom_id on orders and subscriptions.
    /// Format: "{subscriptionId}:{tenantId}" or a direct GUID in custom_id.
    /// </summary>
    private static Guid? ExtractTenantIdFromPayPalPayload(string payload)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(payload);
            var root = doc.RootElement;

            // PayPal: resource.custom_id
            if (root.TryGetProperty("resource", out var resource) &&
                resource.TryGetProperty("custom_id", out var customId))
            {
                var customIdStr = customId.GetString() ?? "";
                // Format: "{subscriptionId}:{tenantId}"
                var separatorIdx = customIdStr.LastIndexOf(':');
                if (separatorIdx > 0)
                {
                    var candidate = customIdStr[(separatorIdx + 1)..];
                    if (Guid.TryParse(candidate, out var tid)) return tid;
                }
                // Direct tenantId
                if (Guid.TryParse(customIdStr, out var directTid)) return directTid;
            }

            // PayPal: resource.purchase_units[0].custom_id
            if (root.TryGetProperty("resource", out var res2) &&
                res2.TryGetProperty("purchase_units", out var units) &&
                units.GetArrayLength() > 0)
            {
                var firstUnit = units[0];
                if (firstUnit.TryGetProperty("custom_id", out var puCustomId))
                {
                    var puStr = puCustomId.GetString() ?? "";
                    var separatorIdx = puStr.LastIndexOf(':');
                    if (separatorIdx > 0)
                    {
                        var candidate = puStr[(separatorIdx + 1)..];
                        if (Guid.TryParse(candidate, out var tid)) return tid;
                    }
                    if (Guid.TryParse(puStr, out var directTid)) return directTid;
                }
            }
        }
        catch
        {
            // Not critical — fall back to platform-level verification
        }

        return null;
    }
}
