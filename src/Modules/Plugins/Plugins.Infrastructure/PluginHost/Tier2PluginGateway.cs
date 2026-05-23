using Core.Application.Abstractions.Plugins;
using Microsoft.Extensions.Logging;
using Plugins.Domain.Entities;
using Plugins.Domain.Interfaces;

namespace Plugins.Infrastructure.PluginHost;

/// <summary>
/// HTTP gateway for Tier 2 (sandboxed) plugins.
/// Forwards API calls to the plugin's remote server and logs execution.
/// </summary>
public sealed class Tier2PluginGateway(
    IPluginInstallationRepository installationRepo,
    IPluginExecutionLogRepository logRepo,
    IHttpClientFactory httpClientFactory,
    PluginSandbox sandbox,
    ILogger<Tier2PluginGateway> logger
) : IPluginGateway
{
    public async Task<PluginApiResponse> ForwardAsync(PluginApiRequest request, CancellationToken ct)
    {
        var installation = await installationRepo.GetByIdAsync(request.InstallationId, ct);
        if (installation?.PluginDefinition is null)
            return new PluginApiResponse(404, null, false, "Installation not found");

        // G11: Enforce per-tenant rate limit via Redis-backed PluginSandbox
        var allowed = await sandbox.IsAllowedAsync(request.InstallationId, request.TenantId, ct);
        if (!allowed)
            return new PluginApiResponse(429, null, false, "Plugin API rate limit exceeded. Please try again later.");

        var plugin = installation.PluginDefinition;
        if (string.IsNullOrEmpty(plugin.BaseUrl))
            return new PluginApiResponse(400, null, false, "Plugin has no BaseUrl configured");

        var targetUrl = $"{plugin.BaseUrl.TrimEnd('/')}/{request.Path.TrimStart('/')}";
        var startTime = DateTime.UtcNow;

        try
        {
            var client = httpClientFactory.CreateClient("PluginGateway");
            var httpRequest = new HttpRequestMessage(
                new HttpMethod(request.HttpMethod),
                targetUrl);

            if (request.Headers is not null)
                foreach (var (key, value) in request.Headers)
                    httpRequest.Headers.TryAddWithoutValidation(key, value);

            if (request.BodyJson is not null)
                httpRequest.Content = new StringContent(request.BodyJson, System.Text.Encoding.UTF8, "application/json");

            var response = await client.SendAsync(httpRequest, ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            var durationMs = (int)(DateTime.UtcNow - startTime).TotalMilliseconds;

            await LogExecutionAsync(request.InstallationId, request.TenantId,
                request.Path, request.HttpMethod, (int)response.StatusCode, durationMs, response.IsSuccessStatusCode, null, ct);

            return new PluginApiResponse((int)response.StatusCode, body, response.IsSuccessStatusCode, null);
        }
        catch (Exception ex)
        {
            var durationMs = (int)(DateTime.UtcNow - startTime).TotalMilliseconds;
            logger.LogError(ex, "Plugin gateway error for {InstallationId} → {Path}", request.InstallationId, request.Path);

            await LogExecutionAsync(request.InstallationId, request.TenantId,
                request.Path, request.HttpMethod, 0, durationMs, false, ex.Message, ct);

            return new PluginApiResponse(502, null, false, "Plugin gateway error");
        }
    }

    private async Task LogExecutionAsync(Guid installationId, Guid tenantId, string path, string method,
        int statusCode, int durationMs, bool isSuccess, string? error, CancellationToken ct)
    {
        var log = new PluginExecutionLog
        {
            Id = Guid.NewGuid(),
            PluginInstallationId = installationId,
            TenantId = tenantId,
            Endpoint = path,
            HttpMethod = method,
            HttpStatusCode = statusCode == 0 ? null : statusCode,
            DurationMs = durationMs,
            IsSuccess = isSuccess,
            ErrorMessage = error,
            ExecutedAt = DateTime.UtcNow,
        };

        await logRepo.AddAsync(log, ct);
    }
}
