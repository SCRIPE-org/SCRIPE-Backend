using System.Globalization;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Billing.ProcessPayPalWebhook;

public sealed partial class ProcessPayPalWebhookCommandHandler
{
    private async Task<Result> HandleSubscriptionActivated(
        WebhookVerificationResult evt,
        CancellationToken ct
    )
    {
        var subId = ExtractSubscriptionId(evt);
        if (subId is null)
            return Result.Success();

        var (amount, currencyEnum) = ParseLegacyAmountAndCurrency(evt);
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

    private async Task<Result> HandleOrderApproved(
        WebhookVerificationResult evt,
        CancellationToken ct
    )
    {
        var subId = ExtractSubscriptionId(evt);
        if (subId is null)
            return Result.Success();

        var (amount, currencyEnum) = ParseLegacyAmountAndCurrency(evt);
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

    private static (decimal Amount, Currency Currency) ParseLegacyAmountAndCurrency(
        WebhookVerificationResult evt
    )
    {
        decimal.TryParse(evt.Metadata.GetValueOrDefault("amount", "0"), out var amount);
        var currency = evt.Metadata.GetValueOrDefault("currency", "USD");
        var currencyEnum = Enum.TryParse<Currency>(currency, true, out var curr)
            ? curr
            : Currency.USD;
        return (amount, currencyEnum);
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

    private static Guid? ExtractSubscriptionId(WebhookVerificationResult evt)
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
}
