using System.Text.Json;

namespace Entitlements.Application.Commands.Billing.ProcessPaymobWebhook;

internal static class PaymobWebhookSafeMetadata
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly HashSet<string> SafeKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "amount_cents",
        "currency",
        "merchant_order_id",
        "paymob_order_id",
        "paymob_success",
        "paymob_transaction_id",
    };

    public static string Serialize(IReadOnlyDictionary<string, string> metadata)
    {
        var safe = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in metadata)
        {
            if (!SafeKeys.Contains(key) || string.IsNullOrWhiteSpace(value))
                continue;

            var sanitized = value.Replace("\r", " ").Replace("\n", " ").Trim();
            safe[key] = sanitized.Length <= 500 ? sanitized : sanitized[..500];
        }

        return safe.Count == 0 ? "{}" : JsonSerializer.Serialize(safe, JsonOptions);
    }
}
