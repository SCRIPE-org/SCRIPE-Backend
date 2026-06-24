using System.Text.Json;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook;

/// <summary>
/// Defines utility methods and parameters for the public component within the identity, billing, or system layers.
/// </summary>
public static class StripeWebhookSafeMetadata
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly HashSet<string> SafeExactKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "amount_discount",
        "amount_paid",
        "amount_received",
        "amount_refunded",
        "amount_total",
        "currency",
        "platform",
        "scr_user_sub_id",
        "scripeBillingCycle",
        "stripe_charge_id",
        "stripe_checkout_session_id",
        "stripe_customer_id",
        "stripe_event_created_utc",
        "stripe_invoice_id",
        "stripe_payment_intent_id",
        "stripe_payment_status",
        "stripe_session_mode",
        "stripe_status",
        "stripe_subscription_id",
        "stripe_transaction_id",
    };

    private static readonly string[] SafeSuffixes =
    [
        "_billing_cycle",
        "_checkout_flow",
        "_currency",
        "_discount_amount",
        "_edition_id",
        "_original_amount",
        "_pending_signup_session_id",
        "_promotion_name",
        "_subscription_id",
        "_tenant_id",
        "_user_sub_id",
    ];

    public static Dictionary<string, string> Filter(IReadOnlyDictionary<string, string> metadata)
    {
        var safe = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (key, value) in metadata)
        {
            if (!IsSafeKey(key) || string.IsNullOrWhiteSpace(value))
                continue;

            var cleanValue = value
                .Replace("\r", " ")
                .Replace("\n", " ")
                .Trim();

            if (cleanValue.Length > 500)
                cleanValue = cleanValue[..500];

            safe[key] = cleanValue;
        }

        return safe;
    }

    public static string Serialize(IReadOnlyDictionary<string, string> metadata)
    {
        var safe = Filter(metadata);
        return safe.Count == 0 ? "{}" : JsonSerializer.Serialize(safe, JsonOptions);
    }

    public static Dictionary<string, string> Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(json, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static bool IsSafeKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return false;

        if (SafeExactKeys.Contains(key))
            return true;

        return SafeSuffixes.Any(suffix => key.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
    }
}
