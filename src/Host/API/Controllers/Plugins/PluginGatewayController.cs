using API.Extensions;
using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Plugins;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.Plugins;

/// <summary>
/// Plugin Gateway API — forwards authenticated HTTP requests to Tier 2 (sandboxed) plugin servers.
///
/// This controller acts as the secure reverse proxy between the SCRIPE tenant frontend
/// and remote Tier 2 plugin endpoints. All forwarded requests are:
///   - Authenticated (JWT required)
///   - Rate-limited (per-user ASP.NET Core policy)
///   - Metered by <see cref="IPluginGateway"/> (Redis-backed PluginSandbox)
///   - Logged to PluginExecutionLog for audit and analytics
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/plugin-gateway")]
[Authorize]
[BelongsToModule("Plugins")]
[EnableRateLimiting("per-user")]
public class PluginGatewayController(
    IPluginGateway gateway,
    ICurrentUser currentUser,
    IIdEncryptionService idEncryption,
    IFeatureChecker featureChecker,
    ILogger<PluginGatewayController> logger
) : ControllerBase
{
    /// <summary>
    /// Forwards an HTTP request to the Tier 2 plugin server identified by <paramref name="installationId"/>.
    /// Supports all HTTP methods (GET, POST, PUT, PATCH, DELETE) via catch-all route.
    /// </summary>
    /// <param name="installationId">The plugin installation ID (encrypted in transit, decrypted by ASP.NET model binder).</param>
    /// <param name="path">The relative path within the plugin API (everything after the installation segment).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The proxied HTTP response from the plugin server.</returns>
    [HttpGet("{installationId}/{**path}")]
    [HttpPost("{installationId}/{**path}")]
    [HttpPut("{installationId}/{**path}")]
    [HttpPatch("{installationId}/{**path}")]
    [HttpDelete("{installationId}/{**path}")]
    [UserOnly]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> Forward(
        string installationId,
        string path,
        CancellationToken ct
    )
    {
        var tenantId = currentUser.EffectiveTenantId;
        if (tenantId is null)
        {
            logger.LogWarning("PluginGateway: Request rejected — no effective tenant ID in JWT.");
            return this.UnauthorizedError("Tenant context is required.");
        }

        // This action calls IPluginGateway directly instead of going through the Mediator,
        // so FeatureCheckBehavior (which enforces IRequireFeature on commands/queries) never
        // runs here. Without this explicit check, a tenant whose edition doesn't include
        // Plugins.Enabled (e.g. downgraded off a plan that used to include it) could still
        // reach a Tier 2 plugin's remote server via any PluginInstallation row it retained.
        var pluginsEnabled = await featureChecker.IsEnabledAsync(
            tenantId.Value,
            "Plugins.Enabled",
            ct
        );
        if (!pluginsEnabled)
        {
            logger.LogWarning(
                "PluginGateway: Request rejected — Plugins.Enabled is false for tenant {TenantId}.",
                tenantId.Value
            );
            return this.ForbiddenError("Plugins feature is not available for your edition.");
        }

        var decryptedInstallationIdOrNull = idEncryption.TryDecrypt(installationId);
        if (decryptedInstallationIdOrNull is null || decryptedInstallationIdOrNull == Guid.Empty)
            return this.BadRequestError("Invalid installation ID.");
        var decryptedInstallationId = decryptedInstallationIdOrNull.Value;

        // Read request body
        string? bodyJson = null;
        if (Request.ContentLength > 0 && Request.Body.CanRead)
        {
            using var reader = new StreamReader(Request.Body, leaveOpen: true);
            bodyJson = await reader.ReadToEndAsync(ct);
        }

        // Forward only safe request headers. User auth/cookie/CSRF headers are
        // intentionally stripped so tenant session credentials are never leaked
        // to external plugin services.
        var forwardHeaders = new Dictionary<string, string>();
        foreach (var h in Request.Headers)
        {
            if (!IsHopByHopHeader(h.Key))
            {
                forwardHeaders[h.Key] = h.Value.ToString();
            }
        }

        var pluginRequest = new PluginApiRequest(
            InstallationId: decryptedInstallationId,
            TenantId: tenantId.Value,
            Path: path ?? string.Empty,
            HttpMethod: Request.Method,
            BodyJson: bodyJson,
            Headers: forwardHeaders
        );

        logger.LogDebug(
            "Forwarding {Method} /{Path} to plugin installation {InstallationId} for tenant {TenantId}",
            Request.Method,
            path,
            decryptedInstallationId,
            tenantId.Value
        );

        var response = await gateway.ForwardAsync(pluginRequest, ct);

        if (response.StatusCode == 429)
            return StatusCode(
                429,
                new ErrorResponse(
                    429,
                    "RateLimitExceeded",
                    response.ErrorMessage ?? "Rate limit exceeded."
                )
            );

        if (response.StatusCode == 403)
            return this.ForbiddenError(
                response.ErrorMessage ?? "Plugin installation lacks required permission grants."
            );

        if (response.StatusCode == 404)
            return this.NotFoundError(response.ErrorMessage ?? "Not found.");

        if (!response.IsSuccess)
        {
            return response.StatusCode switch
            {
                400 => this.BadRequestError(response.ErrorMessage ?? "Bad request."),
                502 => StatusCode(
                    502,
                    new ErrorResponse(502, "BadGateway", response.ErrorMessage ?? "Bad gateway.")
                ),
                _ => StatusCode(
                    response.StatusCode,
                    new ErrorResponse(
                        response.StatusCode,
                        "PluginError",
                        response.ErrorMessage ?? "Plugin error."
                    )
                ),
            };
        }

        return Content(response.BodyJson ?? string.Empty, "application/json");
    }

    /// <summary>Returns true for hop-by-hop headers that must not be forwarded.</summary>
    private static bool IsHopByHopHeader(string headerName) =>
        headerName.Equals("Connection", StringComparison.OrdinalIgnoreCase)
        || headerName.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase)
        || headerName.Equals("Keep-Alive", StringComparison.OrdinalIgnoreCase)
        || headerName.Equals("Upgrade", StringComparison.OrdinalIgnoreCase)
        || headerName.Equals("Host", StringComparison.OrdinalIgnoreCase)
        || headerName.Equals("Authorization", StringComparison.OrdinalIgnoreCase)
        || headerName.Equals("Cookie", StringComparison.OrdinalIgnoreCase)
        || headerName.Equals("Set-Cookie", StringComparison.OrdinalIgnoreCase)
        || headerName.Equals("X-CSRF-Token", StringComparison.OrdinalIgnoreCase);
}
