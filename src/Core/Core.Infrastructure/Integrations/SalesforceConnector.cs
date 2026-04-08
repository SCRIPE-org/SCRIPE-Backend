using Core.Application.Abstractions.Integrations;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Core.Infrastructure.Integrations;

/// <summary>
/// Salesforce integration connector.
/// Pushes records and events via Salesforce REST API using OAuth2 bearer token.
/// </summary>
public class SalesforceConnector : IIntegrationConnector
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<SalesforceConnector> _logger;

    public SalesforceConnector(HttpClient httpClient, ILogger<SalesforceConnector> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public ConnectorType Type => ConnectorType.Salesforce;
    public string DisplayName => "Salesforce";
    public ConnectorCapability Capabilities =>
        ConnectorCapability.SendMessage | ConnectorCapability.TwoWaySync | ConnectorCapability.UserProvisioning;

    public async Task<IntegrationTestResult> TestConnectionAsync(string configJson, CancellationToken ct = default)
    {
        try
        {
            var config = JsonSerializer.Deserialize<SalesforceConfig>(configJson);
            if (config == null || string.IsNullOrWhiteSpace(config.InstanceUrl))
                return new IntegrationTestResult(false, "Instance URL is required");

            var request = new HttpRequestMessage(HttpMethod.Get,
                $"{config.InstanceUrl.TrimEnd('/')}/services/data/v59.0/");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.AccessToken);

            var response = await _httpClient.SendAsync(request, ct);

            return new IntegrationTestResult(
                response.IsSuccessStatusCode,
                response.IsSuccessStatusCode ? "Salesforce connection verified" : $"HTTP {(int)response.StatusCode}",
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
            var config = JsonSerializer.Deserialize<SalesforceConfig>(configJson);
            var errors = new List<string>();
            if (string.IsNullOrWhiteSpace(config?.InstanceUrl)) errors.Add("InstanceUrl is required");
            if (string.IsNullOrWhiteSpace(config?.AccessToken)) errors.Add("AccessToken is required");
            return Task.FromResult(new IntegrationValidationResult(errors.Count == 0, errors));
        }
        catch (Exception ex)
        {
            return Task.FromResult(new IntegrationValidationResult(false, [ex.Message]));
        }
    }

    public async Task<IntegrationSendResult> SendAsync(string configJson, IntegrationPayload payload, CancellationToken ct = default)
    {
        var config = JsonSerializer.Deserialize<SalesforceConfig>(configJson)
            ?? throw new InvalidOperationException("Invalid Salesforce configuration");

        var sObjectType = config.SObjectType ?? "Task";
        var sfPayload = new
        {
            Subject = $"[NEXORA] {payload.EventType}: {payload.EntityType}",
            Description = $"Entity: {payload.EntityType} ({payload.EntityId})\n" +
                          $"Tenant: {payload.TenantId}\n" +
                          $"Timestamp: {payload.Timestamp:O}\n" +
                          $"Data: {payload.DataJson}",
            Status = "Not Started",
            Priority = "Normal",
        };

        var request = new HttpRequestMessage(HttpMethod.Post,
            $"{config.InstanceUrl.TrimEnd('/')}/services/data/v59.0/sobjects/{sObjectType}/");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.AccessToken);
        request.Content = JsonContent.Create(sfPayload);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var response = await _httpClient.SendAsync(request, ct);
        sw.Stop();

        _logger.LogInformation("Salesforce {SObjectType} created for event {EventType}",
            sObjectType, payload.EventType);

        return new IntegrationSendResult(
            response.IsSuccessStatusCode,
            response.IsSuccessStatusCode ? $"{sObjectType} created" : $"HTTP {(int)response.StatusCode}",
            (int)response.StatusCode,
            (int)sw.ElapsedMilliseconds);
    }

    private record SalesforceConfig
    {
        public string InstanceUrl { get; init; } = string.Empty;
        public string AccessToken { get; init; } = string.Empty;
        public string? RefreshToken { get; init; }
        public string? ClientId { get; init; }
        public string? ClientSecret { get; init; }
        public string? SObjectType { get; init; }
    }
}
