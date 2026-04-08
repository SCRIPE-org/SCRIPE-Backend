using Core.Application.Abstractions.Integrations;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Core.Infrastructure.Integrations;

/// <summary>
/// ServiceNow integration connector.
/// Creates incidents and syncs records via ServiceNow Table API.
/// </summary>
public class ServiceNowConnector : IIntegrationConnector
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<ServiceNowConnector> _logger;

    public ServiceNowConnector(HttpClient httpClient, ILogger<ServiceNowConnector> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public ConnectorType Type => ConnectorType.ServiceNow;
    public string DisplayName => "ServiceNow";
    public ConnectorCapability Capabilities =>
        ConnectorCapability.SendMessage | ConnectorCapability.TwoWaySync | ConnectorCapability.EventTrigger;

    public async Task<IntegrationTestResult> TestConnectionAsync(string configJson, CancellationToken ct = default)
    {
        try
        {
            var config = JsonSerializer.Deserialize<ServiceNowConfig>(configJson);
            if (config == null || string.IsNullOrWhiteSpace(config.InstanceUrl))
                return new IntegrationTestResult(false, "Instance URL is required");

            var request = new HttpRequestMessage(HttpMethod.Get,
                $"{config.InstanceUrl.TrimEnd('/')}/api/now/table/sys_user?sysparm_limit=1");
            SetAuth(request, config);

            var response = await _httpClient.SendAsync(request, ct);

            return new IntegrationTestResult(
                response.IsSuccessStatusCode,
                response.IsSuccessStatusCode ? "ServiceNow connection verified" : $"HTTP {(int)response.StatusCode}",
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
            var config = JsonSerializer.Deserialize<ServiceNowConfig>(configJson);
            var errors = new List<string>();
            if (string.IsNullOrWhiteSpace(config?.InstanceUrl)) errors.Add("InstanceUrl is required");
            if (string.IsNullOrWhiteSpace(config?.Username)) errors.Add("Username is required");
            if (string.IsNullOrWhiteSpace(config?.Password)) errors.Add("Password is required");
            return Task.FromResult(new IntegrationValidationResult(errors.Count == 0, errors));
        }
        catch (Exception ex)
        {
            return Task.FromResult(new IntegrationValidationResult(false, [ex.Message]));
        }
    }

    public async Task<IntegrationSendResult> SendAsync(string configJson, IntegrationPayload payload, CancellationToken ct = default)
    {
        var config = JsonSerializer.Deserialize<ServiceNowConfig>(configJson)
            ?? throw new InvalidOperationException("Invalid ServiceNow configuration");

        var tableName = config.TableName ?? "incident";
        var snowPayload = new
        {
            short_description = $"[NEXORA] {payload.EventType}: {payload.EntityType}",
            description = $"Entity: {payload.EntityType} ({payload.EntityId})\n" +
                          $"Tenant: {payload.TenantId}\n" +
                          $"Timestamp: {payload.Timestamp:O}",
            urgency = "2",
            impact = "3",
            category = "Software",
        };

        var request = new HttpRequestMessage(HttpMethod.Post,
            $"{config.InstanceUrl.TrimEnd('/')}/api/now/table/{tableName}");
        SetAuth(request, config);
        request.Content = JsonContent.Create(snowPayload);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var response = await _httpClient.SendAsync(request, ct);
        sw.Stop();

        _logger.LogInformation("ServiceNow {Table} created for event {EventType}",
            tableName, payload.EventType);

        return new IntegrationSendResult(
            response.IsSuccessStatusCode,
            response.IsSuccessStatusCode ? $"{tableName} created" : $"HTTP {(int)response.StatusCode}",
            (int)response.StatusCode,
            (int)sw.ElapsedMilliseconds);
    }

    private static void SetAuth(HttpRequestMessage request, ServiceNowConfig config)
    {
        var credentials = Convert.ToBase64String(
            System.Text.Encoding.ASCII.GetBytes($"{config.Username}:{config.Password}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    private record ServiceNowConfig
    {
        public string InstanceUrl { get; init; } = string.Empty;
        public string Username { get; init; } = string.Empty;
        public string Password { get; init; } = string.Empty;
        public string? TableName { get; init; }
    }
}
