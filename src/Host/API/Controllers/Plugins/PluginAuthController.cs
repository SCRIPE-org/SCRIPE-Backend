
using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Plugins.Application.Abstractions;
using Plugins.Domain.Interfaces;
using Plugins.Application.DTOs;

namespace API.Controllers.Plugins;

/// <summary>
/// Plugin Auth API — Tier 2 plugins exchange their long-lived API key for a short-lived,
/// signed JWT scoped to the installation's tenant.
/// 
/// <para>
/// <b>Flow:</b>
/// <list type="number">
///   <item>Plugin sends <c>POST /plugin-api/v1/tokens/exchange</c> with API key + installation ID</item>
///   <item>Server validates the API key hash against the database</item>
///   <item>Server returns a real signed JWT (1h expiry) with plugin-scoped claims</item>
///   <item>Plugin uses this JWT as <c>Authorization: Bearer {token}</c> on subsequent API calls</item>
/// </list>
/// </para>
/// 
/// <para>
/// <b>Security:</b> This endpoint is <c>[AllowAnonymous]</c> because the plugin authenticates
/// via API key, not an existing JWT. The returned token has <c>admin=false</c> and <c>scope=plugin-api</c>,
/// preventing privilege escalation to admin endpoints.
/// </para>
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("plugin-api/v{version:apiVersion}/tokens")]
[AllowAnonymous]
[BelongsToModule("Plugins")]
[EnableRateLimiting("per-user")]
public class PluginAuthController(
    IPluginApiKeyRepository apiKeyRepository,
    IPluginTokenService pluginTokenService,
    IPluginsUnitOfWork unitOfWork,
    IIdEncryptionService idEncryption
) : ControllerBase
{
    /// <summary>
    /// Exchange a plugin API key for a short-lived, signed access token.
    /// 
    /// <para>
    /// The returned token is a real JWT signed with the platform's HMAC-SHA256 key.
    /// It includes the following claims:
    /// <list type="bullet">
    ///   <item><c>sub</c> — installation ID</item>
    ///   <item><c>tenant_id</c> — owning tenant ID</item>
    ///   <item><c>scope</c> — "plugin-api"</item>
    ///   <item><c>plugin_id</c> — definition ID</item>
    ///   <item><c>plugin_token</c> — "true"</item>
    ///   <item><c>admin</c> — "false"</item>
    /// </list>
    /// Token expires in 1 hour. Plugins must re-exchange before expiry.
    /// </para>
    /// </summary>
    /// <param name="request">The API key and installation ID to validate.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// A JSON object containing <c>access_token</c>, <c>token_type</c>, <c>expires_in</c>,
    /// <c>tenant_id</c>, and <c>installation_id</c>.
    /// </returns>
    /// <response code="200">Returns the signed JWT and metadata.</response>
    /// <response code="400">Invalid installation ID format.</response>
    /// <response code="401">Invalid, inactive, or expired API key.</response>
    [HttpPost("exchange")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Exchange([FromBody] TokenExchangeRequest request, CancellationToken ct)
    {
        var installationIdOpt = idEncryption.TryDecrypt(request.InstallationId);
        if (installationIdOpt == null)
            return BadRequest(new { error = "Invalid installation ID format." });

        var installationId = installationIdOpt.Value;

        var apiKey = await apiKeyRepository.GetActiveByHashAsync(
            ComputeHash(request.ApiKey), installationId, ct);

        if (apiKey is null || !apiKey.IsActive)
            return Unauthorized(new { error = "Invalid or expired plugin API key." });

        if (apiKey.ExpiresAt.HasValue && apiKey.ExpiresAt < DateTime.UtcNow)
            return Unauthorized(new { error = "Plugin API key has expired." });

        // Update last-used timestamp and persist the change
        apiKey.LastUsedAt = DateTime.UtcNow;
        await unitOfWork.SaveChangesAsync(ct);

        // Generate a real signed JWT with plugin-scoped claims.
        // The PluginDefinitionId is resolved through the Installation navigation property
        // (eager-loaded by GetActiveByHashAsync) or defaults to empty if not loaded.
        var pluginDefinitionId = apiKey.PluginInstallation?.PluginDefinitionId ?? Guid.Empty;

        var accessToken = pluginTokenService.GeneratePluginToken(
            installationId: apiKey.PluginInstallationId,
            tenantId: apiKey.TenantId,
            pluginDefinitionId: pluginDefinitionId
        );

        var response = new TokenExchangeResponse(
            AccessToken: accessToken,
            TokenType: "Bearer",
            ExpiresIn: 3600,
            TenantId: idEncryption.Encrypt(apiKey.TenantId),
            InstallationId: idEncryption.Encrypt(apiKey.PluginInstallationId)
        );

        return Ok(response);
    }

    /// <summary>
    /// Computes a SHA-256 hash of the raw API key for secure comparison against stored hashes.
    /// API keys are never stored in plaintext — only their hash is persisted.
    /// </summary>
    /// <param name="input">The raw API key string to hash.</param>
    /// <returns>A lowercase hex-encoded SHA-256 hash.</returns>
    private static string ComputeHash(string input)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(input);
        var hash = System.Security.Cryptography.SHA256.HashData(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
