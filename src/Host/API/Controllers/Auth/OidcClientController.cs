using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Application.Queries.IdentityProvider;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// OIDC Client endpoints for SSO login.
/// Public endpoints — no authentication required.
/// Used by both Admin and User login pages to initiate and handle SSO login.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/oidc")]
[BelongsToModule("Auth")]
[EnableRateLimiting("Login")]
public class OidcClientController : ControllerBase
{
    private readonly ISender _mediator;

    public OidcClientController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get available login providers for the admin login page.
    /// Returns providers enabled for admins in the current tenant scope.
    /// No secrets or internal configuration are exposed.
    /// </summary>
    [HttpGet("providers/admin")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAdminProviders(
        [FromQuery]
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? tenantId = null,
        [FromQuery] string mode = "inherit",
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetEnabledIdentityProvidersQuery(tenantId, IsAdminFlow: true, mode),
            ct
        );
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return Ok(result.Value);
    }

    /// <summary>
    /// Get available login providers for the user login page.
    /// Returns providers enabled for users in the current tenant scope.
    /// </summary>
    [HttpGet("providers/user")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUserProviders(
        [FromQuery]
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? tenantId = null,
        [FromQuery] string mode = "inherit",
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetEnabledIdentityProvidersQuery(tenantId, IsAdminFlow: false, mode),
            ct
        );
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return Ok(result.Value);
    }

    /// <summary>
    /// Initiate SSO login — generates the authorization URL.
    /// The frontend should redirect the user to the returned URL.
    /// </summary>
    [HttpPost("challenge")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Challenge(
        [FromBody] OidcChallengeRequest request,
        CancellationToken ct
    )
    {
        var callbackUrl =
            request.RedirectUri ?? $"{Request.Scheme}://{Request.Host}/api/v1/auth/oidc/callback";

        var result = await _mediator.Send(
            new InitiateOidcChallengeCommand(request.ProviderId, callbackUrl),
            ct
        );
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok(
            new
            {
                authorizationUrl = result.Value.AuthorizationUrl,
                codeVerifier = result.Value.CodeVerifier,
                state = result.Value.State,
            }
        );
    }

    /// <summary>
    /// Handle SSO callback — exchanges the auth code for user information,
    /// finds or links the admin/user, and generates a JWT session.
    /// </summary>
    [HttpPost("callback")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Callback(
        [FromBody] OidcCallbackRequest request,
        CancellationToken ct
    )
    {
        var callbackUrl =
            request.RedirectUri ?? $"{Request.Scheme}://{Request.Host}/api/v1/auth/oidc/callback";
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();

        var result = await _mediator.Send(
            new ProcessOidcCallbackCommand(
                request.ProviderId,
                request.Code,
                request.CodeVerifier,
                request.State,
                callbackUrl,
                ip
            ),
            ct
        );

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        var authResult = result.Value;
        if (authResult.NoLinkedAccount)
        {
            return NotFound(
                new
                {
                    error = "no_linked_account",
                    message = "No linked account found for this external identity.",
                    providerName = authResult.ProviderName,
                    email = authResult.Email,
                    name = authResult.Name,
                    providerKey = authResult.ProviderKey,
                    identityProviderId = authResult.IdentityProviderId,
                }
            );
        }

        if (authResult.RequiresWorkspaceSelection)
        {
            return Ok(
                new
                {
                    requiresWorkspaceSelection = true,
                    availableWorkspaces = authResult.AvailableWorkspaces,
                    token = authResult.Token,
                    providerName = authResult.ProviderName,
                    email = authResult.Email,
                    providerKey = authResult.ProviderKey,
                    identityProviderId = authResult.IdentityProviderId,
                }
            );
        }

        return Ok(
            new
            {
                type = authResult.Type,
                accessToken = authResult.AccessToken,
                refreshToken = authResult.RefreshToken,
                expiresAt = authResult.ExpiresAt,
                providerName = authResult.ProviderName,
                email = authResult.Email,
                subscriptionStatus = authResult.SubscriptionStatus,
                gracePhase = authResult.GracePhase,
                editionName = authResult.EditionName,
            }
        );
    }

    /// <summary>
    /// Complete workspace selection for OIDC login.
    /// Exchanges a short-lived OIDC session token and selected workspace ID for JWT tokens.
    /// </summary>
    [HttpPost("complete-workspace-selection")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CompleteWorkspaceSelection(
        [FromBody] OidcWorkspaceSelectionRequest request,
        CancellationToken ct
    )
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();

        var result = await _mediator.Send(
            new CompleteOidcWorkspaceSelectionCommand(request.Token, request.TenantId, ip),
            ct
        );

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        var authResult = result.Value;
        return Ok(
            new
            {
                type = authResult.Type,
                accessToken = authResult.AccessToken,
                refreshToken = authResult.RefreshToken,
                expiresAt = authResult.ExpiresAt,
                providerName = authResult.ProviderName,
                email = authResult.Email,
                subscriptionStatus = authResult.SubscriptionStatus,
                gracePhase = authResult.GracePhase,
                editionName = authResult.EditionName,
            }
        );
    }
}

// â”€â”€â”€ Request DTOs â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

/// <summary>
/// Represents the OidcWorkspaceSelectionRequest type.
/// </summary>
public record OidcWorkspaceSelectionRequest(string Token, string TenantId);

/// <summary>
/// Represents the OidcChallengeRequest type.
/// </summary>
public record OidcChallengeRequest(string ProviderId, string? RedirectUri);

/// <summary>
/// Represents the OidcCallbackRequest type.
/// </summary>
public record OidcCallbackRequest(
    string ProviderId,
    string Code,
    string CodeVerifier,
    string State,
    string? RedirectUri
);
