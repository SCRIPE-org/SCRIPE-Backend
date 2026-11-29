using Core.Application.Abstractions.Payment;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook;

/// <summary>
/// Defines utility methods and parameters for the public component within the identity, billing, or system layers.
/// </summary>
public static class StripeWebhookTransactionIds
{
    public static string Resolve(
        WebhookVerificationResult verification,
        string? paymentIntentId = null
    )
    {
        if (!string.IsNullOrWhiteSpace(paymentIntentId))
            return $"stripe:payment_intent:{paymentIntentId}";

        if (TryMetadata(verification, "stripe_payment_intent_id", out var metadataPaymentIntentId))
            return $"stripe:payment_intent:{metadataPaymentIntentId}";

        if (TryMetadata(verification, "stripe_invoice_id", out var invoiceId))
            return $"stripe:invoice:{invoiceId}";

        if (TryMetadata(verification, "stripe_checkout_session_id", out var checkoutSessionId))
            return $"stripe:checkout_session:{checkoutSessionId}";

        return $"stripe:event:{verification.EventId}";
    }

    public static string Resolve(GatewayCheckoutSessionInfo gatewaySession)
    {
        var gatewayPrefix = ResolveGatewayPrefix(gatewaySession.Metadata);

        if (!string.IsNullOrWhiteSpace(gatewaySession.GatewayPaymentIntentId))
            return $"{gatewayPrefix}:payment_intent:{gatewaySession.GatewayPaymentIntentId.Trim()}";

        if (!string.IsNullOrWhiteSpace(gatewaySession.GatewayInvoiceId))
            return $"{gatewayPrefix}:invoice:{gatewaySession.GatewayInvoiceId.Trim()}";

        return $"{gatewayPrefix}:checkout_session:{gatewaySession.SessionId.Trim()}";
    }

    private static string ResolveGatewayPrefix(IReadOnlyDictionary<string, string> metadata)
    {
        if (
            metadata.TryGetValue("payment_gateway", out var gateway)
            && !string.IsNullOrWhiteSpace(gateway)
        )
        {
            return gateway.Trim().ToLowerInvariant();
        }

        return "stripe";
    }

    private static bool TryMetadata(
        WebhookVerificationResult verification,
        string key,
        out string value
    )
    {
        value = string.Empty;

        if (!verification.Metadata.TryGetValue(key, out var raw) || string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        value = raw.Trim();
        return true;
    }
}
