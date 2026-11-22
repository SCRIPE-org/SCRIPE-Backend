using System;
using System.Collections.Generic;
using System.Globalization;
using Core.Application.Abstractions.Payment;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook;

/// <summary>
/// Builds a payment audit summary from a verified Stripe webhook without storing
/// the full gateway payload. Keep this whitelist small: no emails, signatures,
/// tokens, addresses, or arbitrary metadata values.
/// </summary>
public static class StripeWebhookAuditSummary
{
    public static string Build(
        WebhookVerificationResult verification,
        params (string Key, string? Value)[] extras
    )
    {
        var parts = new List<string>
        {
            Pair("event_id", verification.EventId),
            Pair("event_type", verification.EventType),
        };

        AppendMetadata(
            parts,
            verification.Metadata,
            "checkout_session_id",
            "stripe_checkout_session_id"
        );
        AppendMetadata(parts, verification.Metadata, "payment_status", "stripe_payment_status");
        AppendMetadata(parts, verification.Metadata, "session_mode", "stripe_session_mode");
        AppendMetadata(
            parts,
            verification.Metadata,
            "payment_intent_id",
            "stripe_payment_intent_id"
        );
        AppendMetadata(parts, verification.Metadata, "subscription_id", "stripe_subscription_id");
        AppendMetadata(parts, verification.Metadata, "invoice_id", "stripe_invoice_id");
        AppendMetadata(parts, verification.Metadata, "customer_id", "stripe_customer_id");
        AppendMetadata(parts, verification.Metadata, "currency", "currency");
        AppendMetadata(parts, verification.Metadata, "amount_total", "amount_total");

        foreach (var (key, value) in extras)
            Append(parts, key, value);

        var summary = string.Join(';', parts);
        return summary.Length <= 3900 ? summary : summary[..3900];
    }

    public static string Decimal(decimal value) =>
        value.ToString("F2", CultureInfo.InvariantCulture);

    private static void AppendMetadata(
        ICollection<string> parts,
        IReadOnlyDictionary<string, string> metadata,
        string outputKey,
        string metadataKey
    )
    {
        if (metadata.TryGetValue(metadataKey, out var value))
            Append(parts, outputKey, value);
    }

    private static void Append(ICollection<string> parts, string key, string? value)
    {
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value))
            return;

        parts.Add(Pair(key, value));
    }

    private static string Pair(string key, string? value)
    {
        var cleanValue = (value ?? string.Empty)
            .Replace("\r", " ")
            .Replace("\n", " ")
            .Replace(';', ',')
            .Trim();

        if (cleanValue.Length > 250)
            cleanValue = cleanValue[..250];

        return $"{key}={cleanValue}";
    }
}
