using Core.Application.Abstractions.Integrations;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;
using System.Net.Http.Json;
using System.Text.Json;

namespace Core.Infrastructure.Integrations;

/// <summary>
/// Zapier integration connector.
/// Sends trigger events to Zapier webhooks (Zaps) with structured JSON payloads.
/// </summary>
public class ZapierConnector : IIntegrationConnector
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<ZapierConnector> _logger;

    public ZapierConnector(HttpClient httpClient, ILogger<ZapierConnector> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public ConnectorType Type => ConnectorType.Zapier;
    public string DisplayName => "Zapier";
    public ConnectorCapability Capabilities => ConnectorCapability.SendMessage | ConnectorCapability.EventTrigger;

    public async Task<IntegrationTestResult> TestConnectionAsync(string configJson, CancellationToken ct = default)
    {
        try
        {
            var config = JsonSerializer.Deserialize<ZapierConfig>(configJson);
            if (config == null || string.IsNullOrWhiteSpace(config.WebhookUrl))
                return new IntegrationTestResult(false, "Webhook URL is required");

            var testPayload = new { test = true, timestamp = DateTime.UtcNow, source = "nexora" };
            var response = await _httpClient.PostAsJsonAsync(config.WebhookUrl, testPayload, ct);

            return new IntegrationTestResult(
                response.IsSuccessStatusCode,
                response.IsSuccessStatusCode ? "Zapier webhook is reachable" : $"HTTP {(int)response.StatusCode}",
                (int)response.StatusCode);
        }
        catch (Exception ex)
        {
            return new IntegrationTestResult(false, ex.Message);
        }
    }

    public Task<IntegrationValidationResult> ValidateConfigAsync(string configJson, CancellationToken ct = default)
    {
        try
        {
            var config = JsonSerializer.Deserialize<ZapierConfig>(configJson);
            var errors = new List<string>();
            if (config == null || string.IsNullOrWhiteSpace(config.WebhookUrl))
                errors.Add("WebhookUrl is required");
            return Task.FromResult(new IntegrationValidationResult(errors.Count == 0, errors));
        }
        catch (Exception ex)
        {
            return Task.FromResult(new IntegrationValidationResult(false, [ex.Message]));
        }
    }

    public async Task<IntegrationSendResult> SendAsync(string configJson, IntegrationPayload payload, CancellationToken ct = default)
    {
        var config = JsonSerializer.Deserialize<ZapierConfig>(configJson)
            ?? throw new InvalidOperationException("Invalid Zapier configuration");

        var zapPayload = new
        {
            eventType = payload.EventType,
            entityType = payload.EntityType,
            entityId = payload.EntityId,
            tenantId = payload.TenantId,
            timestamp = payload.Timestamp,
            data = !string.IsNullOrEmpty(payload.DataJson)
                ? JsonSerializer.Deserialize<JsonElement>(payload.DataJson)
                : (object?)null,
        };

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var response = await _httpClient.PostAsJsonAsync(config.WebhookUrl, zapPayload, ct);
        sw.Stop();

        _logger.LogInformation("Zapier event sent: {EventType} → {WebhookUrl}", payload.EventType, config.WebhookUrl);

        return new IntegrationSendResult(
            response.IsSuccessStatusCode,
            response.IsSuccessStatusCode ? "OK" : $"HTTP {(int)response.StatusCode}",
            (int)response.StatusCode,
            (int)sw.ElapsedMilliseconds);
    }

    private record ZapierConfig
    {
        public string WebhookUrl { get; init; } = string.Empty;
    }
}
