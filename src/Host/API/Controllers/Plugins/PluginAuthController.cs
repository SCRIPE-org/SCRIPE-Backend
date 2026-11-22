using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Plugins.Application.Commands.Auth.ExchangePluginToken;
using Plugins.Application.DTOs;

namespace API.Controllers.Plugins;

/// <summary>
/// Plugin Auth API — Tier 2 plugins exchange their long-lived API key for a short-lived,
/// signed JWT scoped to the installation's tenant.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("plugin-api/v{version:apiVersion}/tokens")]
[AllowAnonymous]
[BelongsToModule("Plugins")]
[EnableRateLimiting("per-user")]
public class PluginAuthController(ISender mediator, IIdEncryptionService idEncryption)
    : ControllerBase
{
    /// <summary>
    /// Exchange a plugin API key for a short-lived, signed access token.
    /// </summary>
    [HttpPost("exchange")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Exchange(
        [FromBody] TokenExchangeRequest request,
        CancellationToken ct
    )
    {
        var installationIdOpt = idEncryption.TryDecrypt(request.InstallationId);
        if (installationIdOpt == null)
            return this.BadRequestError("Invalid installation ID format.");

        var installationId = installationIdOpt.Value;

        var command = new ExchangePluginTokenCommand(request.ApiKey, installationId);
        var result = await mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        var exchangeResult = result.Value;

        var response = new TokenExchangeResponse(
            AccessToken: exchangeResult.AccessToken,
            TokenType: "Bearer",
            ExpiresIn: 3600,
            TenantId: idEncryption.Encrypt(exchangeResult.TenantId),
            InstallationId: idEncryption.Encrypt(exchangeResult.PluginInstallationId)
        );

        return Ok(response);
    }
}
