using Core.Application.Abstractions.Integrations;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;
using System.Net.Http.Json;
using System.Text.Json;

namespace Core.Infrastructure.Integrations;

/// <summary>
/// Microsoft Teams connector — sends notifications via Incoming Webhooks.
/// </summary>
public class TeamsConnector : IIntegrationConnector
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<TeamsConnector> _logger;

    public TeamsConnector(IHttpClientFactory httpClientFactory, ILogger<TeamsConnector> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public ConnectorType Type => ConnectorType.MicrosoftTeams;
    public string DisplayName => "Microsoft Teams";
    public ConnectorCapability Capabilities => ConnectorCapability.SendMessage | ConnectorCapability.EventTrigger;

    public async Task<IntegrationTestResult> TestConnectionAsync(string configJson, CancellationToken ct = default)
    {
        try
        {
            var config = ParseConfig(configJson);
            var client = _httpClientFactory.CreateClient();
            var card = CreateAdaptiveCard("Integration Test", "🔗 NEXORA integration test — connection successful!");
            var response = await client.PostAsJsonAsync(config.WebhookUrl, card, ct);
            return new IntegrationTestResult(response.IsSuccessStatusCode,
                response.IsSuccessStatusCode ? "Connected" : $"HTTP {(int)response.StatusCode}",
                (int)response.StatusCode);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Teams connection test failed");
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
            var card = CreateAdaptiveCard(
                payload.EventType,
                $"Entity: {payload.EntityType} | ID: {payload.EntityId}\nTimestamp: {payload.Timestamp:u}");
            var response = await client.PostAsJsonAsync(config.WebhookUrl, card, ct);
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
            if (string.IsNullOrWhiteSpace(config.WebhookUrl))
                errors.Add("WebhookUrl is required.");
        }
        catch (JsonException ex)
        {
            errors.Add($"Invalid JSON: {ex.Message}");
        }
        return Task.FromResult(new IntegrationValidationResult(errors.Count == 0, errors));
    }

    private static object CreateAdaptiveCard(string title, string body) => new
    {
        type = "message",
        attachments = new[]
        {
            new
            {
                contentType = "application/vnd.microsoft.card.adaptive",
                content = new
                {
                    type = "AdaptiveCard",
                    version = "1.4",
                    body = new object[]
                    {
                        new { type = "TextBlock", text = title, weight = "Bolder", size = "Medium" },
                        new { type = "TextBlock", text = body, wrap = true }
                    }
                }
            }
        }
    };

    private static TeamsConfig ParseConfig(string json) =>
        JsonSerializer.Deserialize<TeamsConfig>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
        ?? new TeamsConfig();

    private sealed record TeamsConfig
    {
        public string WebhookUrl { get; init; } = string.Empty;
    }
}
