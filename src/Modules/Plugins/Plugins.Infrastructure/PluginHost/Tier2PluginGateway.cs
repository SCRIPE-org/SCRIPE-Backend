using System.Net;
using Core.Application.Abstractions.Plugins;
using Core.Infrastructure.Services;
using Microsoft.Extensions.Logging;
using Plugins.Domain.Entities;
using Plugins.Domain.Interfaces;

namespace Plugins.Infrastructure.PluginHost;

/// <summary>
/// HTTP gateway for Tier 2 remote plugins.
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
    public async Task<PluginApiResponse> ForwardAsync(
        PluginApiRequest request,
        CancellationToken ct
    )
    {
        var installation = await installationRepo.GetByIdAsync(request.InstallationId, ct);

        // Explicit tenant-ownership check, matching every other installation-scoped
        // handler in this module (ActivatePluginCommandHandler, SetPluginDataCommandHandler,
        // SubscribePluginWebhookCommandHandler, etc.). Today this is defense-in-depth only:
        // Repository<>.GetByIdAsync queries the plain DbSet (no IgnoreQueryFilters()), so the
        // ambient per-request EF tenant filter (BaseDbContext.ApplyTenantFilters) already
        // filters out a foreign-tenant installationId before this method ever sees it, and
        // that filter's CurrentTenantId resolves to the identical tenant as this request's
        // ICurrentUser.EffectiveTenantId. But that protection is entirely implicit -- a future
        // caching layer, a queued/background retry, or any code path that builds PluginsDbContext
        // without the live per-request ICurrentUser would silently reopen cross-tenant access
        // with nothing here to catch it.
        if (
            installation?.PluginDefinition is null
            || installation.IsDeleted
            || installation.TenantId != request.TenantId
        )
            return new PluginApiResponse(404, null, false, "Installation not found");

        if (installation.Status != Domain.Enums.InstallationStatus.Active)
            return new PluginApiResponse(403, null, false, "Plugin installation is not active.");

        if (
            !Plugins.Application.Abstractions.PluginRuntimePermissions.HasRequiredGatewayGrants(
                installation,
                request.TenantId,
                out var missingPermissions
            )
        )
        {
            var reason =
                missingPermissions.Count > 0
                    ? $"Plugin installation lacks required permission grants: {string.Join(", ", missingPermissions)}"
                    : "Plugin installation has no granted permissions.";

            logger.LogWarning(
                "Plugin gateway blocked installation {InstallationId} for tenant {TenantId}: {Reason}",
                request.InstallationId,
                request.TenantId,
                reason
            );

            await LogExecutionAsync(
                request.InstallationId,
                request.TenantId,
                request.Path,
                request.HttpMethod,
                403,
                0,
                false,
                reason,
                ct
            );

            return new PluginApiResponse(403, null, false, reason);
        }

        // G11: Enforce per-tenant rate limit via Redis-backed PluginSandbox
        var allowed = await sandbox.IsAllowedAsync(request.InstallationId, request.TenantId, ct);
        if (!allowed)
            return new PluginApiResponse(
                429,
                null,
                false,
                "Plugin API rate limit exceeded. Please try again later."
            );

        var plugin = installation.PluginDefinition;
        if (string.IsNullOrEmpty(plugin.BaseUrl))
            return new PluginApiResponse(400, null, false, "Plugin has no BaseUrl configured");

        var (targetUri, validationError) = await BuildValidatedTargetUriAsync(
            plugin.BaseUrl,
            request.Path,
            ct
        );
        if (targetUri is null)
        {
            logger.LogWarning(
                "Plugin gateway blocked unsafe target for installation {InstallationId}: {Reason}",
                request.InstallationId,
                validationError
            );

            await LogExecutionAsync(
                request.InstallationId,
                request.TenantId,
                request.Path,
                request.HttpMethod,
                400,
                0,
                false,
                validationError,
                ct
            );

            return new PluginApiResponse(400, null, false, validationError);
        }

        var startTime = DateTime.UtcNow;

        try
        {
            var client = httpClientFactory.CreateClient("PluginGateway");
            var httpRequest = new HttpRequestMessage(new HttpMethod(request.HttpMethod), targetUri);

            if (request.Headers is not null)
                foreach (var (key, value) in request.Headers)
                    if (!IsSensitiveForwardedHeader(key))
                        httpRequest.Headers.TryAddWithoutValidation(key, value);

            if (request.BodyJson is not null)
                httpRequest.Content = new StringContent(
                    request.BodyJson,
                    System.Text.Encoding.UTF8,
                    "application/json"
                );

            var response = await client.SendAsync(httpRequest, ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            var durationMs = (int)(DateTime.UtcNow - startTime).TotalMilliseconds;

            await LogExecutionAsync(
                request.InstallationId,
                request.TenantId,
                request.Path,
                request.HttpMethod,
                (int)response.StatusCode,
                durationMs,
                response.IsSuccessStatusCode,
                null,
                ct
            );

            return new PluginApiResponse(
                (int)response.StatusCode,
                body,
                response.IsSuccessStatusCode,
                null
            );
        }
        catch (Exception ex)
        {
            var durationMs = (int)(DateTime.UtcNow - startTime).TotalMilliseconds;
            logger.LogWarning(
                "Plugin gateway request failed for {InstallationId} → {Path}: {Reason}",
                request.InstallationId,
                request.Path,
                ex.Message
            );

            await LogExecutionAsync(
                request.InstallationId,
                request.TenantId,
                request.Path,
                request.HttpMethod,
                0,
                durationMs,
                false,
                ex.Message,
                ct
            );

            return new PluginApiResponse(502, null, false, "Plugin gateway error");
        }
    }

    private static async Task<(Uri? TargetUri, string? Error)> BuildValidatedTargetUriAsync(
        string baseUrl,
        string path,
        CancellationToken ct
    )
    {
        if (!Uri.TryCreate(baseUrl.TrimEnd('/') + "/", UriKind.Absolute, out var baseUri))
            return (null, "Plugin BaseUrl is not a valid absolute URL");

        if (!baseUri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            return (null, "Plugin BaseUrl must use HTTPS");

        if (!string.IsNullOrEmpty(baseUri.UserInfo))
            return (null, "Plugin BaseUrl must not contain credentials");

        var relativePath = (path ?? string.Empty).TrimStart('/');
        if (!Uri.TryCreate(baseUri, relativePath, out var targetUri))
            return (null, "Plugin target URL is invalid");

        if (!targetUri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            return (null, "Plugin target URL must use HTTPS");

        if (!targetUri.Host.Equals(baseUri.Host, StringComparison.OrdinalIgnoreCase))
            return (null, "Plugin target URL host must match BaseUrl host");

        IPAddress[] addresses;
        try
        {
            addresses = await Dns.GetHostAddressesAsync(targetUri.DnsSafeHost);
        }
        catch
        {
            return (null, "Plugin BaseUrl host could not be resolved");
        }

        if (addresses.Length == 0)
            return (null, "Plugin BaseUrl host has no DNS addresses");

        if (addresses.Any(WebhookDeliveryEngine.IsPrivateOrReservedIp))
            return (null, "Plugin BaseUrl resolves to a private or reserved IP address");

        ct.ThrowIfCancellationRequested();
        return (targetUri, null);
    }

    private static bool IsSensitiveForwardedHeader(string headerName) =>
        headerName.Equals("Connection", StringComparison.OrdinalIgnoreCase)
        || headerName.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase)
        || headerName.Equals("Keep-Alive", StringComparison.OrdinalIgnoreCase)
        || headerName.Equals("Upgrade", StringComparison.OrdinalIgnoreCase)
        || headerName.Equals("Host", StringComparison.OrdinalIgnoreCase)
        || headerName.Equals("Authorization", StringComparison.OrdinalIgnoreCase)
        || headerName.Equals("Cookie", StringComparison.OrdinalIgnoreCase)
        || headerName.Equals("Set-Cookie", StringComparison.OrdinalIgnoreCase)
        || headerName.Equals("X-CSRF-Token", StringComparison.OrdinalIgnoreCase);

    private async Task LogExecutionAsync(
        Guid installationId,
        Guid tenantId,
        string path,
        string method,
        int statusCode,
        int durationMs,
        bool isSuccess,
        string? error,
        CancellationToken ct
    )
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
