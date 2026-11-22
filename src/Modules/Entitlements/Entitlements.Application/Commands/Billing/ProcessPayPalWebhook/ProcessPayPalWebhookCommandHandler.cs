using System.Globalization;
using System.Security.Cryptography;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Billing.ProcessPayPalWebhook;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Billing.ProcessPayPalWebhook;

/// <summary>
/// Handles incoming PayPal webhook events.
/// Responsibilities of THIS handler:
///   1. Extract tenant context from PayPal custom_id
///   2. Verify PayPal webhook signature
///   3. Check idempotency (delegate to orchestrator)
///   4. Route event type to orchestrator methods
///
/// All subscription lifecycle, invoice creation, transaction recording,
/// commission tracking, and event dispatch is handled by IWebhookOrchestrator.
///
/// Supported events:
///   BILLING.SUBSCRIPTION.ACTIVATED   → ActivateTenantSubscriptionAsync
///   BILLING.SUBSCRIPTION.CANCELLED   → CancelTenantSubscriptionAsync
///   BILLING.SUBSCRIPTION.SUSPENDED   → SuspendTenantSubscriptionAsync
///   PAYMENT.SALE.COMPLETED           → RecordTenantRecurringPaymentAsync
///   PAYMENT.SALE.REFUNDED            → RecordTenantRefundAsync
///   CHECKOUT.ORDER.APPROVED          → ActivateTenantSubscriptionAsync (lifetime/one-time)
/// </summary>
public sealed class ProcessPayPalWebhookCommandHandler
    : IRequestHandler<ProcessPayPalWebhookCommand, Result>
{
    private readonly IServiceProvider _services;
    private readonly IWebhookOrchestrator _orchestrator;
    private readonly ITenantPaymentGatewayContext _tenantGatewayContext;
    private readonly IIdEncryptionService _encryptionService;
    private readonly ILogger<ProcessPayPalWebhookCommandHandler> _logger;

    public ProcessPayPalWebhookCommandHandler(
        IServiceProvider services,
        IWebhookOrchestrator orchestrator,
        ITenantPaymentGatewayContext tenantGatewayContext,
        IIdEncryptionService encryptionService,
        ILogger<ProcessPayPalWebhookCommandHandler> logger
    )
    {
        _services = services;
        _orchestrator = orchestrator;
        _tenantGatewayContext = tenantGatewayContext;
        _encryptionService = encryptionService;
        _logger = logger;
    }

    public async Task<Result> Handle(ProcessPayPalWebhookCommand request, CancellationToken ct)
    {
        // Step 1: Extract tenantId from PayPal custom_id for tenant-scoped verification
        var tenantId = ExtractTenantIdFromPayPalPayload(request.Payload);
        if (tenantId.HasValue)
        {
            var tenantGatewayRepo = _services.GetService<ITenantPaymentGatewayRepository>();
            if (tenantGatewayRepo is not null)
            {
                var tenantGateways = await tenantGatewayRepo.GetByTenantAsync(tenantId.Value, ct);
                var paypalGateway = tenantGateways.FirstOrDefault(g =>
                    g.Gateway == PaymentGatewayType.PayPal && g.IsEnabled
                );
                if (paypalGateway is not null)
                {
                    try
                    {
                        var apiKey = !string.IsNullOrEmpty(paypalGateway.EncryptedApiKey)
                            ? _encryptionService.DecryptString(paypalGateway.EncryptedApiKey)
                            : "";
                        var secretKey = !string.IsNullOrEmpty(paypalGateway.EncryptedSecretKey)
                            ? _encryptionService.DecryptString(paypalGateway.EncryptedSecretKey)
                            : "";
                        var webhookId = !string.IsNullOrEmpty(paypalGateway.EncryptedWebhookSecret)
                            ? _encryptionService.DecryptString(paypalGateway.EncryptedWebhookSecret)
                            : "";

                        _tenantGatewayContext.SetOverride(
                            paypalGateway.Gateway,
                            apiKey,
                            secretKey,
                            webhookId
                        );
                        _logger.LogInformation(
                            "PayPal webhook: Using tenant-scoped credentials for Tenant {TenantId}",
                            tenantId.Value
                        );
                    }
                    catch (Exception ex) when (ex is CryptographicException or FormatException)
                    {
                        // A stale key rotation or corrupted row must not crash webhook processing —
                        // fall back to platform defaults; signature verification below will then
                        // fail cleanly (controlled Result.Failure) instead of throwing here.
                        _logger.LogWarning(
                            ex,
                            "PayPal webhook: failed to decrypt tenant-scoped gateway credentials for Tenant {TenantId}; falling back to platform defaults",
                            tenantId.Value
                        );
                    }
                }
            }
        }

        // Step 2: Verify webhook signature via PayPal API
        var gateway = _services.GetRequiredKeyedService<IPaymentGateway>("PayPal");
        var verification = await gateway.VerifyWebhookAsync(
            request.Payload,
            request.SignatureHeaders,
            ct
        );
        _tenantGatewayContext.Clear();

        if (!verification.IsValid)
        {
            _logger.LogWarning("PayPal webhook signature verification failed");
            return Result.Failure(
                Error.Validation("Webhook.Error", "Invalid PayPal webhook signature")
            );
        }

        _logger.LogInformation(
            "Processing PayPal webhook: {EventType} ({EventId})",
            verification.EventType,
            verification.EventId
        );

        // Step 3: Idempotency check — skip if already processed
        if (await _orchestrator.IsTransactionAlreadyProcessedAsync(verification.EventId, ct))
            return Result.Success();

        // Step 4: Route to orchestrator
        return verification.EventType switch
        {
            "BILLING.SUBSCRIPTION.ACTIVATED" => await HandleSubscriptionActivated(verification, ct),
            "BILLING.SUBSCRIPTION.CANCELLED" => await _orchestrator.CancelTenantSubscriptionAsync(
                verification.Metadata.GetValueOrDefault("paypal_subscription_id", ""),
                ct
            ),
            "BILLING.SUBSCRIPTION.SUSPENDED" => await _orchestrator.SuspendTenantSubscriptionAsync(
                verification.Metadata.GetValueOrDefault("paypal_subscription_id", ""),
                graceDays: 7,
                ct
            ),
            "PAYMENT.SALE.COMPLETED" => await HandlePaymentCompleted(verification, ct),
            "PAYMENT.SALE.REFUNDED" => await HandleSaleRefunded(verification, ct),
            "CHECKOUT.ORDER.APPROVED" => await HandleOrderApproved(verification, ct),
            _ => HandleUnknownEvent(verification),
        };
    }

    private async Task<Result> HandleSubscriptionActivated(
        WebhookVerificationResult evt,
        CancellationToken ct
    )
    {
        var subId = ExtractSubscriptionId(evt);
        if (subId is null)
            return Result.Success();

        var amountStr = evt.Metadata.GetValueOrDefault("amount", "0");
        decimal.TryParse(amountStr, out var amount);
        var currency = evt.Metadata.GetValueOrDefault("currency", "USD");
        var currencyEnum = Enum.TryParse<Currency>(currency, true, out var curr)
            ? curr
            : Currency.USD;

        return await _orchestrator.ActivateTenantSubscriptionAsync(
            subscriptionId: subId.Value,
            gateway: PaymentGatewayType.PayPal,
            gatewayCustomerId: evt.Metadata.GetValueOrDefault("paypal_payer_id", ""),
            gatewaySubscriptionId: evt.Metadata.GetValueOrDefault("paypal_subscription_id", ""),
            amount: amount,
            currency: currencyEnum,
            gatewayTransactionId: evt.EventId,
            ct
        );
    }

    private async Task<Result> HandlePaymentCompleted(
        WebhookVerificationResult evt,
        CancellationToken ct
    )
    {
        if (!TryParseAmountAndCurrency(evt, out var amount, out var currencyEnum))
            return InvalidPaymentResource();

        var paypalSubId = evt.Metadata.GetValueOrDefault("paypal_subscription_id", "");
        var paypalSaleId = evt.Metadata.GetValueOrDefault("paypal_sale_id", "");

        if (string.IsNullOrWhiteSpace(paypalSubId) || string.IsNullOrWhiteSpace(paypalSaleId))
            return InvalidPaymentResource();

        return await _orchestrator.RecordTenantRecurringPaymentAsync(
            gatewaySubscriptionId: paypalSubId,
            gateway: PaymentGatewayType.PayPal,
            gatewayTransactionId: paypalSaleId,
            amount: amount,
            currency: currencyEnum,
            ct
        );
    }

    private async Task<Result> HandleSaleRefunded(
        WebhookVerificationResult evt,
        CancellationToken ct
    )
    {
        if (!TryParseAmountAndCurrency(evt, out var amount, out var currency))
            return InvalidPaymentResource();

        var saleId = evt.Metadata.GetValueOrDefault("paypal_sale_id", "");
        var refundId = evt.Metadata.GetValueOrDefault("paypal_refund_id", "");
        if (string.IsNullOrWhiteSpace(saleId) || string.IsNullOrWhiteSpace(refundId))
            return InvalidPaymentResource();

        return await _orchestrator.RecordTenantRefundAsync(
            saleId,
            refundId,
            amount,
            currency,
            PaymentGatewayType.PayPal,
            ct
        );
    }

    private static bool TryParseAmountAndCurrency(
        WebhookVerificationResult evt,
        out decimal amount,
        out Currency currency
    )
    {
        amount = 0;
        currency = default;
        return decimal.TryParse(
                evt.Metadata.GetValueOrDefault("amount"),
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out amount
            )
            && amount > 0
            && Enum.TryParse(evt.Metadata.GetValueOrDefault("currency"), true, out currency)
            && Enum.IsDefined(currency);
    }

    private static Result InvalidPaymentResource() =>
        Result.Failure(
            Error.Validation(
                "PayPal.InvalidPaymentWebhook",
                "The PayPal payment notification did not include valid transaction, amount, and currency details."
            )
        );

    private async Task<Result> HandleOrderApproved(
        WebhookVerificationResult evt,
        CancellationToken ct
    )
    {
        var subId = ExtractSubscriptionId(evt);
        if (subId is null)
            return Result.Success();

        var amountStr = evt.Metadata.GetValueOrDefault("amount", "0");
        decimal.TryParse(amountStr, out var amount);
        var currency = evt.Metadata.GetValueOrDefault("currency", "USD");
        var currencyEnum = Enum.TryParse<Currency>(currency, true, out var curr)
            ? curr
            : Currency.USD;

        return await _orchestrator.ActivateTenantSubscriptionAsync(
            subscriptionId: subId.Value,
            gateway: PaymentGatewayType.PayPal,
            gatewayCustomerId: evt.Metadata.GetValueOrDefault("paypal_payer_id", ""),
            gatewaySubscriptionId: evt.Metadata.GetValueOrDefault("paypal_order_id", ""),
            amount: amount,
            currency: currencyEnum,
            gatewayTransactionId: evt.EventId,
            ct
        );
    }

    private Result HandleUnknownEvent(WebhookVerificationResult evt)
    {
        _logger.LogDebug("Ignoring unhandled PayPal event type: {EventType}", evt.EventType);
        return Result.Success();
    }

    private Guid? ExtractSubscriptionId(WebhookVerificationResult evt)
    {
        var metaKey = evt.Metadata.Keys.FirstOrDefault(k => k.EndsWith("_user_sub_id"));
        if (metaKey is not null && Guid.TryParse(evt.Metadata[metaKey], out var subId))
            return subId;

        if (
            evt.Metadata.TryGetValue("merchant_order_id", out var merchantOrderId)
            && Guid.TryParse(merchantOrderId, out var subId2)
        )
            return subId2;

        return null;
    }

    private static Guid? ExtractTenantIdFromPayPalPayload(string payload)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(payload);
            var root = doc.RootElement;

            if (
                root.TryGetProperty("resource", out var resource)
                && resource.TryGetProperty("custom_id", out var customId)
            )
            {
                var customIdStr = customId.GetString() ?? "";
                var separatorIdx = customIdStr.LastIndexOf(':');
                if (separatorIdx > 0)
                {
                    var candidate = customIdStr[(separatorIdx + 1)..];
                    if (Guid.TryParse(candidate, out var tid))
                        return tid;
                }
                if (Guid.TryParse(customIdStr, out var directTid))
                    return directTid;
            }

            if (
                root.TryGetProperty("resource", out var res2)
                && res2.TryGetProperty("purchase_units", out var units)
                && units.GetArrayLength() > 0
            )
            {
                var firstUnit = units[0];
                if (firstUnit.TryGetProperty("custom_id", out var puCustomId))
                {
                    var puStr = puCustomId.GetString() ?? "";
                    var separatorIdx = puStr.LastIndexOf(':');
                    if (separatorIdx > 0)
                    {
                        var candidate = puStr[(separatorIdx + 1)..];
                        if (Guid.TryParse(candidate, out var tid))
                            return tid;
                    }
                    if (Guid.TryParse(puStr, out var directTid))
                        return directTid;
                }
            }
        }
        catch
        { /* Fall back to platform-level verification */
        }

        return null;
    }
}
