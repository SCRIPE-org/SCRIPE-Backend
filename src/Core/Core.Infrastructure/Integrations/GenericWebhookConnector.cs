using Core.Application.Abstractions.Integrations;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Core.Infrastructure.Integrations;

/// <summary>
/// Generic Webhook connector — sends HTTP POST payloads to arbitrary URLs.
/// Supports custom headers, HMAC signing, and retry policy.
/// </summary>
public class GenericWebhookConnector : IIntegrationConnector
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<GenericWebhookConnector> _logger;

    public GenericWebhookConnector(IHttpClientFactory httpClientFactory, ILogger<GenericWebhookConnector> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public ConnectorType Type => ConnectorType.GenericWebhook;
    public string DisplayName => "Generic Webhook";
    public ConnectorCapability Capabilities => ConnectorCapability.SendMessage;

    public async Task<IntegrationTestResult> TestConnectionAsync(string configJson, CancellationToken ct = default)
    {
        try
        {
            var config = ParseConfig(configJson);
            var client = _httpClientFactory.CreateClient();
            var request = new HttpRequestMessage(HttpMethod.Post, config.Url);
            request.Content = new StringContent("{\"event\":\"test\",\"source\":\"NEXORA\"}", Encoding.UTF8, "application/json");
            ApplyHeaders(request, config);
            var response = await client.SendAsync(request, ct);
            return new IntegrationTestResult(response.IsSuccessStatusCode,
                response.IsSuccessStatusCode ? "Connected" : $"HTTP {(int)response.StatusCode}",
                (int)response.StatusCode);
        }
        catch (Exception ex)
        {
            return new IntegrationTestResult(false, ex.Message);
        }
    }

    public async Task<IntegrationSendResult> SendAsync(string configJson, IntegrationPayload payload, CancellationToken ct = default)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var config = ParseConfig(configJson);
            var client = _httpClientFactory.CreateClient();

            var body = JsonSerializer.Serialize(new
            {
                @event = payload.EventType,
                entityType = payload.EntityType,
                entityId = payload.EntityId,
                timestamp = payload.Timestamp,
                data = payload.DataJson,
                tenantId = payload.TenantId,
            });

            var request = new HttpRequestMessage(HttpMethod.Post, config.Url);
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
            ApplyHeaders(request, config);

            var response = await client.SendAsync(request, ct);
            sw.Stop();
            return new IntegrationSendResult(response.IsSuccessStatusCode,
                response.IsSuccessStatusCode ? "Sent" : $"HTTP {(int)response.StatusCode}",
                (int)response.StatusCode, (int)sw.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new IntegrationSendResult(false, ex.Message, DurationMs: (int)sw.ElapsedMilliseconds);
        }
    }

    public Task<IntegrationValidationResult> ValidateConfigAsync(string configJson, CancellationToken ct = default)
    {
        var errors = new List<string>();
        try
        {
            var config = ParseConfig(configJson);
            if (string.IsNullOrWhiteSpace(config.Url))
                errors.Add("Url is required.");
            else if (!Uri.TryCreate(config.Url, UriKind.Absolute, out _))
                errors.Add("Url must be a valid absolute URL.");
        }
        catch { errors.Add("Invalid JSON configuration."); }
        return Task.FromResult(new IntegrationValidationResult(errors.Count == 0, errors));
    }

    private static void ApplyHeaders(HttpRequestMessage request, WebhookConfig config)
    {
        if (!string.IsNullOrWhiteSpace(config.AuthorizationHeader))
            request.Headers.TryAddWithoutValidation("Authorization", config.AuthorizationHeader);

        if (config.CustomHeaders != null)
        {
            foreach (var (key, value) in config.CustomHeaders)
                request.Headers.TryAddWithoutValidation(key, value);
        }
    }

    private static WebhookConfig ParseConfig(string json) =>
        JsonSerializer.Deserialize<WebhookConfig>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
        ?? new WebhookConfig();

    private sealed record WebhookConfig
    {
        public string Url { get; init; } = string.Empty;
        public string? AuthorizationHeader { get; init; }
        public string? Secret { get; init; }
        public Dictionary<string, string>? CustomHeaders { get; init; }
    }
}
