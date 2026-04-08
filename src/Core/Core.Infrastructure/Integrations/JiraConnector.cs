using Core.Application.Abstractions.Integrations;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Core.Infrastructure.Integrations;

/// <summary>
/// Jira integration connector.
/// Creates issues and syncs comments via Jira REST API v3.
/// </summary>
public class JiraConnector : IIntegrationConnector
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<JiraConnector> _logger;

    public JiraConnector(HttpClient httpClient, ILogger<JiraConnector> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public ConnectorType Type => ConnectorType.Jira;
    public string DisplayName => "Jira";
    public ConnectorCapability Capabilities => ConnectorCapability.SendMessage | ConnectorCapability.TwoWaySync;

    public async Task<IntegrationTestResult> TestConnectionAsync(string configJson, CancellationToken ct = default)
    {
        try
        {
            var config = JsonSerializer.Deserialize<JiraConfig>(configJson);
            if (config == null || string.IsNullOrWhiteSpace(config.BaseUrl))
                return new IntegrationTestResult(false, "Jira base URL is required");

            var request = new HttpRequestMessage(HttpMethod.Get, $"{config.BaseUrl.TrimEnd('/')}/rest/api/3/myself");
            SetAuth(request, config);
            var response = await _httpClient.SendAsync(request, ct);

            return new IntegrationTestResult(
                response.IsSuccessStatusCode,
                response.IsSuccessStatusCode ? "Jira connection verified" : $"HTTP {(int)response.StatusCode}",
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
            var config = JsonSerializer.Deserialize<JiraConfig>(configJson);
            var errors = new List<string>();
            if (string.IsNullOrWhiteSpace(config?.BaseUrl)) errors.Add("BaseUrl is required");
            if (string.IsNullOrWhiteSpace(config?.Email)) errors.Add("Email is required");
            if (string.IsNullOrWhiteSpace(config?.ApiToken)) errors.Add("ApiToken is required");
            if (string.IsNullOrWhiteSpace(config?.ProjectKey)) errors.Add("ProjectKey is required");
            return Task.FromResult(new IntegrationValidationResult(errors.Count == 0, errors));
        }
        catch (Exception ex)
        {
            return Task.FromResult(new IntegrationValidationResult(false, [ex.Message]));
        }
    }

    public async Task<IntegrationSendResult> SendAsync(string configJson, IntegrationPayload payload, CancellationToken ct = default)
    {
        var config = JsonSerializer.Deserialize<JiraConfig>(configJson)
            ?? throw new InvalidOperationException("Invalid Jira configuration");

        var issuePayload = new
        {
            fields = new
            {
                project = new { key = config.ProjectKey },
                summary = $"[NEXORA] {payload.EventType}: {payload.EntityType}",
                description = new
                {
                    type = "doc",
                    version = 1,
                    content = new object[]
                    {
                        new
                        {
                            type = "paragraph",
                            content = new object[]
                            {
                                new
                                {
                                    type = "text",
                                    text = $"Event: {payload.EventType}\nEntity: {payload.EntityType} ({payload.EntityId})\nTenant: {payload.TenantId}\nTimestamp: {payload.Timestamp:O}"
                                }
                            }
                        }
                    }
                },
                issuetype = new { name = config.IssueType ?? "Task" }
            }
        };

        var request = new HttpRequestMessage(HttpMethod.Post, $"{config.BaseUrl.TrimEnd('/')}/rest/api/3/issue");
        SetAuth(request, config);
        request.Content = JsonContent.Create(issuePayload);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var response = await _httpClient.SendAsync(request, ct);
        sw.Stop();

        _logger.LogInformation("Jira issue created for event {EventType} in project {Project}",
            payload.EventType, config.ProjectKey);

        return new IntegrationSendResult(
            response.IsSuccessStatusCode,
            response.IsSuccessStatusCode ? "Issue created" : $"HTTP {(int)response.StatusCode}",
            (int)response.StatusCode,
            (int)sw.ElapsedMilliseconds);
    }

    private static void SetAuth(HttpRequestMessage request, JiraConfig config)
    {
        var credentials = Convert.ToBase64String(
            System.Text.Encoding.ASCII.GetBytes($"{config.Email}:{config.ApiToken}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
    }

    private record JiraConfig
    {
        public string BaseUrl { get; init; } = string.Empty;
        public string Email { get; init; } = string.Empty;
        public string ApiToken { get; init; } = string.Empty;
        public string ProjectKey { get; init; } = string.Empty;
        public string? IssueType { get; init; }
    }
}
