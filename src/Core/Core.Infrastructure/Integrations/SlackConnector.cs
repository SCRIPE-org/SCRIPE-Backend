using Core.Application.Abstractions.Integrations;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Core.Infrastructure.Integrations;

/// <summary>
/// Slack integration connector — sends notifications, messages, and alerts
/// via Slack Webhooks or Bot API.
/// </summary>
public class SlackConnector : IIntegrationConnector
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<SlackConnector> _logger;

    public SlackConnector(IHttpClientFactory httpClientFactory, ILogger<SlackConnector> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public ConnectorType Type => ConnectorType.Slack;
    public string DisplayName => "Slack";
    public ConnectorCapability Capabilities => ConnectorCapability.SendMessage | ConnectorCapability.EventTrigger;

    public async Task<IntegrationTestResult> TestConnectionAsync(string configJson, CancellationToken ct = default)
    {
        try
        {
            var config = ParseConfig(configJson);
            if (string.IsNullOrWhiteSpace(config.WebhookUrl))
                return new IntegrationTestResult(false, "Webhook URL is required.");

            var client = _httpClientFactory.CreateClient();
            var payload = new { text = "🔗 NEXORA integration test — connection successful!" };
            var response = await client.PostAsJsonAsync(config.WebhookUrl, payload, ct);
            return new IntegrationTestResult(response.IsSuccessStatusCode,
                response.IsSuccessStatusCode ? "Connected" : $"HTTP {(int)response.StatusCode}",
                (int)response.StatusCode);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Slack connection test failed");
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

            var slackPayload = new
            {
                text = $"*{payload.EventType}*\n{payload.EntityType} `{payload.EntityId}` — {payload.Timestamp:u}",
                blocks = new[]
                {
                    new
                    {
                        type = "section",
                        text = new { type = "mrkdwn", text = $"*{payload.EventType}*\nEntity: `{payload.EntityType}` | ID: `{payload.EntityId}`" }
                    }
                }
            };

            var response = await client.PostAsJsonAsync(config.WebhookUrl, slackPayload, ct);
            sw.Stop();
            return new IntegrationSendResult(response.IsSuccessStatusCode,
                response.IsSuccessStatusCode ? "Sent" : $"HTTP {(int)response.StatusCode}",
                (int)response.StatusCode, (int)sw.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            sw.Stop();
            _logger.LogError(ex, "Slack send failed");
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
            else if (!Uri.TryCreate(config.WebhookUrl, UriKind.Absolute, out _))
                errors.Add("WebhookUrl must be a valid URL.");
        }
        catch (JsonException ex)
        {
            errors.Add($"Invalid JSON: {ex.Message}");
        }
        return Task.FromResult(new IntegrationValidationResult(errors.Count == 0, errors));
    }

    private static SlackConfig ParseConfig(string json) =>
        JsonSerializer.Deserialize<SlackConfig>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
        ?? new SlackConfig();

    private sealed record SlackConfig
    {
        public string WebhookUrl { get; init; } = string.Empty;
        public string? Channel { get; init; }
        public string? BotToken { get; init; }
    }
}
