using API.Extensions;
using API.Filters;
using API.Services;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Integrations.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Response payload describing the active <c>X-API-Key</c> principal without exposing secrets or hashes.
/// </summary>
public sealed record ConnectWhoAmIResponse(
    bool Authenticated,
    string KeyId,
    string KeyPrefix,
    string Name,
    string Environment,
    string TenantId,
    IReadOnlyList<string> Scopes,
    int RateLimitPerMinute,
    int? MonthlyQuota,
    DateTime? ExpiresAtUtc,
    DateTime ServerTimeUtc,
    string ApiBaseUrl
);

/// <summary>
/// Machine-facing SCRIPE CONNECT self-discovery endpoints callable directly via <c>X-API-Key</c>.
/// Intentionally omits <c>[OperationalUserOnly]</c> and enforces an active server-verified
/// <see cref="ApiKeyEffectiveSecurityContext"/> inside the handler.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/integrations/connect")]
[BelongsToModule("Integrations")]
[Resource("integrations")]
[Authorize]
[EnableRateLimiting("per-user")]
public sealed class ConnectDiscoveryController(
    ISender mediator,
    IIdEncryptionService idEncryption,
    ICurrentUser currentUser,
    IConfiguration configuration
) : ControllerBase
{
    private const int DefaultRateLimitPerMinute = 100;

    /// <summary>
    /// Verifies the calling <c>X-API-Key</c> credential and returns its non-sensitive identity,
    /// environment, granted scopes, rate limits, quota, and canonical API base URL.
    /// </summary>
    [HttpGet("whoami")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(ConnectWhoAmIResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> WhoAmI(CancellationToken ct = default)
    {
        if (
            HttpContext is null
            || !HttpContext.Items.TryGetValue(
                ApiKeyRequestItemKeys.EffectiveSecurityContext,
                out var rawContext
            )
            || rawContext is not ApiKeyEffectiveSecurityContext apiKeyContext
            || apiKeyContext.ApiKeyId == Guid.Empty
            || apiKeyContext.TenantId == Guid.Empty
            || !currentUser.IsAuthenticated
            || currentUser.Id != apiKeyContext.ApiKeyId
            || currentUser.TenantId != apiKeyContext.TenantId
        )
        {
            return this.ErrorResult(
                Error.Forbidden(
                    "ApiKey.Required",
                    "This endpoint requires an active X-API-Key credential."
                )
            );
        }

        var encryptedKeyId = idEncryption.Encrypt(apiKeyContext.ApiKeyId);
        var keyResult = await mediator.Send(
            new GetApiKeyByIdQuery(encryptedKeyId, apiKeyContext.TenantId),
            ct
        );
        if (!keyResult.IsSuccess || keyResult.Value is null || !keyResult.Value.IsActive)
        {
            return this.ErrorResult(
                Error.Unauthorized(
                    "ApiKey.Unauthorized",
                    "The presented API key is invalid, expired, or revoked."
                )
            );
        }

        var key = keyResult.Value;
        // Return server-intersected runtime permissions (honors creator-withdrawal and strips platform/wildcard scopes).
        var scopes = apiKeyContext
            .Permissions.Where(static s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(static s => s, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return Ok(
            new ConnectWhoAmIResponse(
                Authenticated: true,
                KeyId: key.Id,
                KeyPrefix: key.Prefix,
                Name: key.Name,
                Environment: key.Environment.ToString(),
                TenantId: idEncryption.Encrypt(apiKeyContext.TenantId),
                Scopes: scopes,
                RateLimitPerMinute: key.RateLimitPerMinute ?? DefaultRateLimitPerMinute,
                MonthlyQuota: key.MonthlyQuota,
                ExpiresAtUtc: key.ExpiresAt,
                ServerTimeUtc: DateTime.UtcNow,
                ApiBaseUrl: ApiKeyPublicBaseUrlHelper.Resolve(configuration, Request)
            )
        );
    }
}
