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
using Entitlements.Application.Abstractions;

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
    private readonly ITenantPaymentGatewayContext _tenantGatewayContext;
    private readonly IIdEncryptionService _encryptionService;
    private readonly ILogger<ProcessPaymobWebhookCommandHandler> _logger;

    public ProcessPaymobWebhookCommandHandler(
        IServiceProvider services,
        ISubscriptionRepository subscriptionRepo,
        IPaymentTransactionRepository transactionRepo,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        ITenantPaymentGatewayContext tenantGatewayContext,
        IIdEncryptionService encryptionService,
        ILogger<ProcessPaymobWebhookCommandHandler> logger)
    {
        _services = services;
        _subscriptionRepo = subscriptionRepo;
        _transactionRepo = transactionRepo;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _tenantGatewayContext = tenantGatewayContext;
        _encryptionService = encryptionService;
        _logger = logger;
    }

    public async Task<Result> Handle(ProcessPaymobWebhookCommand request, CancellationToken ct)
    {
        // Step 0: Attempt to extract tenantId from Paymob metadata for tenant-scoped verification.
        //         Paymob supports custom metadata fields — we embed tenantId in the merchant_order_id
        //         or as a dedicated metadata field during checkout session creation.
        var tenantId = ExtractTenantIdFromPayload(request.Payload);
        if (tenantId.HasValue)
        {
            // Load tenant-scoped HMAC secret for verification
            var tenantGatewayRepo = _services.GetService<ITenantPaymentGatewayRepository>();
            if (tenantGatewayRepo is not null)
            {
                var tenantGateways = await tenantGatewayRepo.GetByTenantAsync(tenantId.Value, ct);
                var paymobGateway = tenantGateways.FirstOrDefault(g =>
                    g.Gateway == PaymentGatewayType.Paymob && g.IsEnabled);
                if (paymobGateway is not null)
                {
                    var apiKey = !string.IsNullOrEmpty(paymobGateway.EncryptedApiKey)
                        ? _encryptionService.DecryptString(paymobGateway.EncryptedApiKey) : "";
                    var secretKey = !string.IsNullOrEmpty(paymobGateway.EncryptedSecretKey)
                        ? _encryptionService.DecryptString(paymobGateway.EncryptedSecretKey) : "";
                    var webhookSecret = !string.IsNullOrEmpty(paymobGateway.EncryptedWebhookSecret)
                        ? _encryptionService.DecryptString(paymobGateway.EncryptedWebhookSecret) : "";

                    _tenantGatewayContext.SetOverride(
                        paymobGateway.Gateway, apiKey, secretKey, webhookSecret);
                    _logger.LogInformation(
                        "Paymob webhook: Using tenant-scoped HMAC for Tenant {TenantId}",
                        tenantId.Value);
                }
            }
        }

        // Step 1: Verify HMAC signature (uses tenant override if set, otherwise platform)
        var gateway = _services.GetRequiredKeyedService<IPaymentGateway>("Paymob");
        var verification = await gateway.VerifyWebhookAsync(
            request.Payload, request.HmacSignature, ct);

        // Clean up tenant context after verification
        _tenantGatewayContext.Clear();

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

    /// <summary>
    /// Extracts the tenantId from the Paymob webhook payload metadata.
    /// Paymob transactions may embed tenantId in the merchant_order_id format:
    ///   "{subscriptionId}:{tenantId}"  or  "{subscriptionId}_T_{tenantId}"
    /// Or in the metadata JSON object under "tenant_id" or "tenantId" keys.
    /// </summary>
    private static Guid? ExtractTenantIdFromPayload(string payload)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(payload);
            var root = doc.RootElement;

            // Check nested obj.order.merchant_order_id (Paymob standard path)
            if (root.TryGetProperty("obj", out var obj) &&
                obj.TryGetProperty("order", out var order) &&
                order.TryGetProperty("merchant_order_id", out var moid))
            {
                var moidStr = moid.GetString() ?? "";
                // Format: "{subscriptionId}:{tenantId}" or "{subscriptionId}_T_{tenantId}"
                var separatorIdx = moidStr.LastIndexOf(':');
                if (separatorIdx < 0) separatorIdx = moidStr.LastIndexOf("_T_", StringComparison.Ordinal);
                if (separatorIdx > 0)
                {
                    var candidate = separatorIdx == moidStr.LastIndexOf(':')
                        ? moidStr[(separatorIdx + 1)..]
                        : moidStr[(moidStr.LastIndexOf("_T_", StringComparison.Ordinal) + 3)..];
                    if (Guid.TryParse(candidate, out var tid)) return tid;
                }
            }

            // Check metadata.tenant_id (custom metadata field)
            if (root.TryGetProperty("obj", out var obj2) &&
                obj2.TryGetProperty("payment_key_claims", out var claims) &&
                claims.TryGetProperty("extra", out var extra) &&
                extra.TryGetProperty("tenant_id", out var tidProp))
            {
                var tidStr = tidProp.GetString();
                if (Guid.TryParse(tidStr, out var tid)) return tid;
            }
        }
        catch
        {
            // Not critical — fall back to platform-level verification
        }

        return null;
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
