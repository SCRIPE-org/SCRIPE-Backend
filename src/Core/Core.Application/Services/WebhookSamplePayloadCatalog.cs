using System.Text.Json;

namespace Core.Application.Services;

/// <summary>
/// Generates static, deterministic, zero-PII JSON sample payloads for webhook event types.
/// Uses RFC 2606 <c>example.invalid</c> domains and synthetic placeholder identifiers exclusively.
/// </summary>
internal static class WebhookSamplePayloadCatalog
{
    private const string SampleTimestamp = "2026-01-15T12:00:00Z";
    private const string SampleDeliveryId = "00000000-0000-4000-8000-000000000101";
    private const string SampleTenantId = "00000000-0000-4000-8000-000000000001";
    private const string SampleEntityId = "00000000-0000-4000-8000-000000000202";

    private static readonly JsonSerializerOptions IndentedJson = new() { WriteIndented = true };

    internal static string GetForEvent(string eventKey, string category)
    {
        var key = string.IsNullOrWhiteSpace(eventKey) ? "event.triggered" : eventKey.Trim();
        var data = BuildDataPayload(key, category);
        var envelope = new
        {
            @event = key,
            deliveryId = SampleDeliveryId,
            timestamp = SampleTimestamp,
            tenantId = SampleTenantId,
            data,
        };

        return JsonSerializer.Serialize(envelope, IndentedJson);
    }

    private static object BuildDataPayload(string eventKey, string category)
    {
        var prefix = eventKey.Split('.', 2)[0].ToLowerInvariant();
        return prefix switch
        {
            "subscription" => new
            {
                subscriptionId = SampleEntityId,
                planCode = "pro-annual",
                status = "active",
            },
            "invoice" => new
            {
                invoiceId = SampleEntityId,
                currency = "USD",
                amountCents = 4900,
                status = "paid",
            },
            "payment" or "refund" or "payout" or "commission" => new
            {
                transactionId = SampleEntityId,
                currency = "USD",
                amountCents = 4900,
                status = eventKey.Contains("fail", StringComparison.OrdinalIgnoreCase)
                    ? "failed"
                    : "succeeded",
            },
            "user" or "member" or "role" => new
            {
                subjectId = SampleEntityId,
                displayName = "Example Member",
                handle = "example.member",
                contactDomain = "example.invalid",
            },
            "tenant" or "edition" or "feature" => new
            {
                resourceId = SampleEntityId,
                slug = "example-org",
                status = "active",
            },
            "compliance" or "audit" or "security" => new
            {
                recordId = SampleEntityId,
                category = string.IsNullOrWhiteSpace(category) ? "Compliance" : category.Trim(),
                status = "recorded",
            },
            _ => new
            {
                id = SampleEntityId,
                category = string.IsNullOrWhiteSpace(category) ? "General" : category.Trim(),
                status = "ok",
            },
        };
    }
}
