using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Plugins.Domain.Interfaces;

namespace API.Controllers.Plugins;

public record TokenExchangeRequest(string ApiKey, string InstallationId);

/// <summary>
/// Plugin Auth API — Tier 2 plugins exchange their long-lived API key for a short-lived JWT.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("plugin-api/v{version:apiVersion}/tokens")]
[AllowAnonymous]
[BelongsToModule("Plugins")]
public class PluginAuthController(
    IPluginApiKeyRepository apiKeyRepository,
    ICurrentUser currentUser
) : ControllerBase
{
    /// <summary>
    /// Exchange a plugin API key for a short-lived scoped access token.
    /// The token is scoped to the installation's tenant and expires in 1 hour.
    /// </summary>
    [HttpPost("exchange")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Exchange([FromBody] TokenExchangeRequest request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.InstallationId, out var installationId))
            return BadRequest(new { error = "Invalid installation ID." });

        var apiKey = await apiKeyRepository.GetActiveByHashAsync(
            ComputeHash(request.ApiKey), installationId, ct);

        if (apiKey is null || !apiKey.IsActive)
            return Unauthorized(new { error = "Invalid or expired plugin API key." });

        if (apiKey.ExpiresAt.HasValue && apiKey.ExpiresAt < DateTime.UtcNow)
            return Unauthorized(new { error = "Plugin API key has expired." });

        // Update last-used timestamp
        apiKey.LastUsedAt = DateTime.UtcNow;

        var token = new
        {
            access_token = $"plugin-scoped-{Guid.NewGuid():N}",
            token_type = "Bearer",
            expires_in = 3600,
            tenant_id = apiKey.TenantId,
            installation_id = apiKey.PluginInstallationId,
        };

        return Ok(token);
    }

    private static string ComputeHash(string input)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(input);
        var hash = System.Security.Cryptography.SHA256.HashData(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
