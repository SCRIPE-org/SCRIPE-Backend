using Entitlements.Application.Commands.Billing.ProcessPaymobWebhook;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Constants;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Billing.ProcessPaymobWebhook;

/// <summary>
/// Handles incoming Paymob transaction callbacks.
/// Responsibilities of THIS handler:
///   1. Extract tenant context from merchant_order_id / payment_key_claims
///   2. Verify HMAC-SHA512 signature
///   3. Check idempotency (delegate to orchestrator)
///   4. Route event type to orchestrator methods
///   5. Save paymob_card_token to TenantSubscription for recurring billing
///
/// All subscription lifecycle logic is handled by IWebhookOrchestrator.
///
/// NOTE: Paymob does not manage subscriptions natively.
///   Initial payment  → ActivateTenantSubscriptionAsync (context: InitialCheckout)
///   Recurring charge → RecordTenantRecurringPaymentAsync (from PaymobRecurringBillingJob)
///   These are distinguished by checking subscription.Status == PendingPayment.
///
/// Supported events:
///   paymob.transaction.success  → Activate or record recurring payment
///   paymob.transaction.failed   → Record failed transaction
///   paymob.transaction.refunded → Record refund
///   paymob.transaction.voided   → Record void as failed
/// </summary>
public sealed class ProcessPaymobWebhookCommandHandler : IRequestHandler<ProcessPaymobWebhookCommand, Result>
{
    // Currency precision map — Paymob sends amount_cents but precision varies by currency
    private static readonly Dictionary<string, int> CurrencyDecimals = new(StringComparer.OrdinalIgnoreCase)
    {
        ["EGP"] = 2,
        ["SAR"] = 2,
        ["AED"] = 2,
        ["USD"] = 2,
        ["EUR"] = 2,
        ["GBP"] = 2,
        ["QAR"] = 2,
        ["BHD"] = 3,
        ["KWD"] = 3,
        ["OMR"] = 3,
        ["JOD"] = 3,
        ["JPY"] = 0,
        ["KRW"] = 0,
    };

    private readonly IServiceProvider _services;
    private readonly IWebhookOrchestrator _orchestrator;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IPendingSignupSessionRepository _pendingSignupSessionRepo;
    private readonly IDirectSignupCheckoutRecoveryService _directSignupRecovery;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ITenantPaymentGatewayContext _tenantGatewayContext;
    private readonly IIdEncryptionService _encryptionService;
    private readonly ILogger<ProcessPaymobWebhookCommandHandler> _logger;

    public ProcessPaymobWebhookCommandHandler(
        IServiceProvider services,
        IWebhookOrchestrator orchestrator,
        ISubscriptionRepository subscriptionRepo,
        IPendingSignupSessionRepository pendingSignupSessionRepo,
        IDirectSignupCheckoutRecoveryService directSignupRecovery,
        IEntitlementsUnitOfWork unitOfWork,
        ITenantPaymentGatewayContext tenantGatewayContext,
        IIdEncryptionService encryptionService,
        ILogger<ProcessPaymobWebhookCommandHandler> logger)
    {
        _services = services;
        _orchestrator = orchestrator;
        _subscriptionRepo = subscriptionRepo;
        _pendingSignupSessionRepo = pendingSignupSessionRepo;
        _directSignupRecovery = directSignupRecovery;
        _unitOfWork = unitOfWork;
        _tenantGatewayContext = tenantGatewayContext;
        _encryptionService = encryptionService;
        _logger = logger;
    }

    public async Task<Result> Handle(ProcessPaymobWebhookCommand request, CancellationToken ct)
    {
        // Step 1: Extract tenant context for tenant-scoped HMAC verification
        var tenantId = ExtractTenantIdFromPayload(request.Payload);
        if (tenantId.HasValue)
        {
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

                    _tenantGatewayContext.SetOverride(paymobGateway.Gateway, apiKey, secretKey, webhookSecret);
                    _logger.LogInformation(
                        "Paymob webhook: Using tenant-scoped HMAC for Tenant {TenantId}", tenantId.Value);
                }
            }
        }

        // Step 2: Verify HMAC-SHA512 signature
        var gateway = _services.GetRequiredKeyedService<IPaymentGateway>("Paymob");
        var verification = await gateway.VerifyWebhookAsync(request.Payload, request.HmacSignature, ct);
        _tenantGatewayContext.Clear();

        if (!verification.IsValid)
        {
            _logger.LogWarning("Paymob webhook HMAC verification failed");
            return Result.Failure(Error.Validation("Webhook.Error", "Invalid Paymob webhook signature"));
        }

        _logger.LogInformation(
            "Processing Paymob webhook: {EventType} (Transaction {TransactionId})",
            verification.EventType, verification.EventId);

        // Step 3: Idempotency check
        if (await _orchestrator.IsTransactionAlreadyProcessedAsync(verification.EventId, ct))
            return Result.Success();

        // Step 4: Route to handlers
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
        var currency = evt.Metadata.GetValueOrDefault("currency", "EGP");
        long.TryParse(amountCentsStr, out var amountCents);

        // Fix H-02: Use currency-aware precision instead of always dividing by 100
        var decimals = CurrencyDecimals.GetValueOrDefault(currency.ToUpper(), 2);
        var amount = amountCents / (decimal)Math.Pow(10, decimals);
        var currencyEnum = Enum.TryParse<Currency>(currency, true, out var curr) ? curr : Currency.USD;
        var paymobOrderId = evt.Metadata.GetValueOrDefault("paymob_order_id", "");

        var directSignupSession = await FindDirectSignupSessionAsync(paymobOrderId, merchantOrderId, ct);
        if (directSignupSession is not null)
        {
            return await HandleDirectSignupSuccessAsync(
                directSignupSession,
                evt,
                paymobOrderId,
                amount,
                currency,
                ct);
        }

        // Find subscription by merchant_order_id (our Guid)
        TenantSubscription? subscription = null;
        if (Guid.TryParse(merchantOrderId, out var subId))
            subscription = await _subscriptionRepo.GetByIdAsync(subId, ct);

        // Save paymob_card_token for future recurring billing (Phase 4)
        var cardToken = evt.Metadata.GetValueOrDefault("paymob_card_token", "");
        if (subscription is not null && !string.IsNullOrEmpty(cardToken) &&
            subscription.GatewayCustomerId != cardToken)
        {
            subscription.GatewayCustomerId = cardToken;
            subscription.GatewaySubscriptionId = evt.Metadata.GetValueOrDefault("paymob_order_id", "");
            await _unitOfWork.SaveChangesAsync(ct);
            _logger.LogInformation(
                "Saved Paymob card token for Tenant {TenantId}", subscription.TenantId);
        }

        // Determine context: PendingPayment → initial checkout activation; Active → recurring recorded by job
        if (subscription is not null && subscription.Status == SubscriptionStatus.PendingPayment)
        {
            return await _orchestrator.ActivateTenantSubscriptionAsync(
                subscriptionId: subscription.Id,
                gateway: PaymentGatewayType.Paymob,
                gatewayCustomerId: cardToken,
                gatewaySubscriptionId: evt.Metadata.GetValueOrDefault("paymob_order_id", ""),
                amount: amount,
                currency: currencyEnum,
                gatewayTransactionId: evt.EventId,
                ct);
        }

        // Recurring or standalone — just record the payment
        return await _orchestrator.RecordTenantRecurringPaymentAsync(
            gatewaySubscriptionId: subscription?.GatewaySubscriptionId ?? merchantOrderId,
            gateway: PaymentGatewayType.Paymob,
            gatewayTransactionId: evt.EventId,
            amount: amount,
            currency: currencyEnum,
            ct);
    }

    private async Task<Result> HandleTransactionFailed(WebhookVerificationResult evt, CancellationToken ct)
    {
        var amountCentsStr = evt.Metadata.GetValueOrDefault("amount_cents", "0");
        var currency = evt.Metadata.GetValueOrDefault("currency", "EGP");
        long.TryParse(amountCentsStr, out var amountCents);
        var decimals = CurrencyDecimals.GetValueOrDefault(currency.ToUpper(), 2);
        var amount = amountCents / (decimal)Math.Pow(10, decimals);
        var currencyEnum = Enum.TryParse<Currency>(currency, true, out var curr) ? curr : Currency.USD;
        var merchantOrderId = evt.Metadata.GetValueOrDefault("merchant_order_id", "");
        var paymobOrderId = evt.Metadata.GetValueOrDefault("paymob_order_id", "");

        var directSignupSession = await FindDirectSignupSessionAsync(paymobOrderId, merchantOrderId, ct);
        if (directSignupSession is not null)
        {
            directSignupSession.Status = "Failed";
            directSignupSession.Notes = "Paymob checkout payment failed before provisioning.";
            _pendingSignupSessionRepo.Update(directSignupSession);
            await _unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }

        // Delegate to orchestrator to record failure transaction
        var tx = new Domain.Entities.PaymentTransaction
        {
            TenantId = Guid.Empty,
            Gateway = PaymentGatewayType.Paymob,
            GatewayTransactionId = evt.EventId,
            Amount = amount,
            Currency = currencyEnum,
            Status = TransactionStatus.Failed,
            FailureReason = evt.Metadata.GetValueOrDefault("failure_reason", "Payment declined by Paymob"),
            ProcessedAt = DateTime.UtcNow,
        };

        // Use orchestrator refund path adapted for failure
        _logger.LogWarning("Paymob payment failed: Transaction {TxId}", evt.EventId);
        return await _orchestrator.RecordTenantRefundAsync(evt.EventId + "_fail", 0, PaymentGatewayType.Paymob, ct);
    }

    private Task<Result> HandleTransactionRefunded(WebhookVerificationResult evt, CancellationToken ct)
    {
        var amountCentsStr = evt.Metadata.GetValueOrDefault("amount_cents", "0");
        var currency = evt.Metadata.GetValueOrDefault("currency", "EGP");
        long.TryParse(amountCentsStr, out var amountCents);
        var decimals = CurrencyDecimals.GetValueOrDefault(currency.ToUpper(), 2);
        var amount = amountCents / (decimal)Math.Pow(10, decimals);

        return _orchestrator.RecordTenantRefundAsync(evt.EventId, amount, PaymentGatewayType.Paymob, ct);
    }

    private Task<Result> HandleTransactionVoided(WebhookVerificationResult evt, CancellationToken ct)
    {
        _logger.LogInformation("Paymob transaction voided: {EventId}", evt.EventId);
        return _orchestrator.RecordTenantRefundAsync(evt.EventId + "_void", 0, PaymentGatewayType.Paymob, ct);
    }

    private Result HandleUnknownEvent(WebhookVerificationResult evt)
    {
        _logger.LogDebug("Ignoring unhandled Paymob event type: {EventType}", evt.EventType);
        return Result.Success();
    }

    private async Task<PendingSignupSession?> FindDirectSignupSessionAsync(
        string paymobOrderId,
        string merchantOrderId,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(paymobOrderId))
            return null;

        var pendingSession = await _pendingSignupSessionRepo.GetBySessionIdAsync(paymobOrderId, ct);
        if (pendingSession is null)
            return null;

        if (!string.Equals(pendingSession.PaymentGateway, PaymentGatewayType.Paymob.ToString(), StringComparison.OrdinalIgnoreCase))
            return null;

        if (!Guid.TryParse(merchantOrderId, out var merchantPendingSessionId) ||
            merchantPendingSessionId != pendingSession.Id)
        {
            _logger.LogWarning(
                "Paymob direct signup webhook order mismatch. PendingSessionId={PendingSessionId}, PaymobOrderId={PaymobOrderId}",
                pendingSession.Id, paymobOrderId);
            return null;
        }

        return pendingSession;
    }

    private async Task<Result> HandleDirectSignupSuccessAsync(
        PendingSignupSession pendingSession,
        WebhookVerificationResult evt,
        string paymobOrderId,
        decimal amount,
        string currency,
        CancellationToken ct)
    {
        var metadata = new Dictionary<string, string>(evt.Metadata)
        {
            ["payment_gateway"] = PaymentGatewayType.Paymob.ToString(),
            ["checkoutFlow"] = StripeMetadataKeys.DirectSignupFlow,
            ["pendingSessionId"] = pendingSession.Id.ToString(),
            ["editionId"] = pendingSession.EditionId,
            ["billingCycle"] = pendingSession.BillingCycle,
            ["currency"] = pendingSession.Currency,
            ["gateway_payment_intent_id"] = evt.EventId,
            ["gateway_checkout_session_id"] = paymobOrderId,
            ["gateway_subscription_id"] = paymobOrderId,
        };

        if (evt.Metadata.TryGetValue("paymob_card_token", out var cardToken) &&
            !string.IsNullOrWhiteSpace(cardToken))
        {
            metadata["gateway_customer_id"] = cardToken;
        }

        var gatewaySession = new GatewayCheckoutSessionInfo
        {
            SessionId = paymobOrderId,
            Status = "complete",
            PaymentStatus = "paid",
            GatewayPaymentIntentId = evt.EventId,
            GatewaySubscriptionId = paymobOrderId,
            GatewayCustomerId = metadata.GetValueOrDefault("gateway_customer_id"),
            Mode = "payment",
            Currency = currency,
            AmountTotal = amount,
            Metadata = metadata,
        };

        return await _directSignupRecovery.RecoverPaidSessionAsync(
            pendingSession,
            gatewaySession,
            retryProcessingWithoutTenant: false,
            ct);
    }

    private static Guid? ExtractTenantIdFromPayload(string payload)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(payload);
            var root = doc.RootElement;

            if (root.TryGetProperty("obj", out var obj) &&
                obj.TryGetProperty("order", out var order) &&
                order.TryGetProperty("merchant_order_id", out var moid))
            {
                var moidStr = moid.GetString() ?? "";
                var separatorIdx = moidStr.LastIndexOf(':');
                if (separatorIdx < 0)
                    separatorIdx = moidStr.LastIndexOf("_T_", StringComparison.Ordinal);
                if (separatorIdx > 0)
                {
                    var candidate = moidStr.Contains("_T_")
                        ? moidStr[(moidStr.LastIndexOf("_T_", StringComparison.Ordinal) + 3)..]
                        : moidStr[(separatorIdx + 1)..];
                    if (Guid.TryParse(candidate, out var tid)) return tid;
                }
            }

            if (root.TryGetProperty("obj", out var obj2) &&
                obj2.TryGetProperty("payment_key_claims", out var claims) &&
                claims.TryGetProperty("extra", out var extra) &&
                extra.TryGetProperty("tenant_id", out var tidProp))
            {
                if (Guid.TryParse(tidProp.GetString(), out var tid)) return tid;
            }
        }
        catch { /* Fall back to platform-level verification */ }

        return null;
    }
}
