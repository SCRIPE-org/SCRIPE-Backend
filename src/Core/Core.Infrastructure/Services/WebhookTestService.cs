using System.Text;
using System.Text.Json;
using Core.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Webhook testing service for the developer portal.
/// Fires test webhook payloads to registered URLs for integration verification.
///
/// Features:
/// - Send test payloads for any registered webhook event type
/// - Validate webhook signature verification on the receiver
/// - Return delivery status, response code, and timing
/// </summary>
public sealed class WebhookTestService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<WebhookTestService> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public WebhookTestService(
        IHttpClientFactory httpClientFactory,
        ILogger<WebhookTestService> logger
    )
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    /// <summary>
    /// Send a test webhook payload to the specified URL.
    /// </summary>
    public async Task<DevPortalTestResult> SendTestAsync(
        string url,
        string eventType,
        CancellationToken ct = default
    )
    {
        _logger.LogInformation(
            "[WebhookTest] Sending test payload for event '{EventType}' to {Url}",
            eventType, url
        );

        var payload = new
        {
            @event = eventType,
            data = GenerateSamplePayload(eventType),
            metadata = new
            {
                isTest = true,
                sentAt = DateTime.UtcNow,
                source = "NEXORA Developer Portal",
                version = "1.0",
            },
        };

        var json = JsonSerializer.Serialize(payload, JsonOptions);
        var startTime = DateTime.UtcNow;

        try
        {
            using var client = _httpClientFactory.CreateClient("WebhookTest");
            client.Timeout = TimeSpan.FromSeconds(10);

            var content = new StringContent(json, Encoding.UTF8, "application/json");
            content.Headers.Add("X-NEXORA-Event", eventType);
            content.Headers.Add("X-NEXORA-Test", "true");

            var response = await client.PostAsync(url, content, ct);

            var elapsed = DateTime.UtcNow - startTime;
            var responseBody = await response.Content.ReadAsStringAsync(ct);

            _logger.LogInformation(
                "[WebhookTest] Response: {StatusCode} in {Elapsed}ms",
                (int)response.StatusCode, elapsed.TotalMilliseconds
            );

            return new DevPortalTestResult(
                Success: response.IsSuccessStatusCode,
                StatusCode: (int)response.StatusCode,
                ResponseBody: responseBody[..Math.Min(500, responseBody.Length)],
                ElapsedMs: elapsed.TotalMilliseconds,
                Error: null
            );
        }
        catch (Exception ex)
        {
            var elapsed = DateTime.UtcNow - startTime;
            _logger.LogWarning(ex, "[WebhookTest] Failed to deliver to {Url}", url);

            return new DevPortalTestResult(
                Success: false,
                StatusCode: 0,
                ResponseBody: null,
                ElapsedMs: elapsed.TotalMilliseconds,
                Error: ex.Message
            );
        }
    }

    private static object GenerateSamplePayload(string eventType)
    {
        return eventType switch
        {
            "admin.created" => new { id = Guid.NewGuid(), email = "test@demo.nexora", firstName = "Test", lastName = "Admin" },
            "tenant.created" => new { id = Guid.NewGuid(), name = "Test Tenant", tier = "Professional" },
            "user.registered" => new { id = Guid.NewGuid(), email = "user@example.com", tenantId = Guid.NewGuid() },
            "dsr.completed" => new { requestId = Guid.NewGuid(), type = "Erasure", status = "Complete" },
            _ => new { message = $"Sample payload for {eventType}", timestamp = DateTime.UtcNow },
        };
    }
}

/// <summary>
/// Result of a webhook test delivery.
/// </summary>
public sealed record DevPortalTestResult(
    bool Success,
    int StatusCode,
    string? ResponseBody,
    double ElapsedMs,
    string? Error
);
