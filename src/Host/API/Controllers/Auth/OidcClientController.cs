using System.Security.Claims;
using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Settings;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Abstractions;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.Options;
using global::Identity.Application.Queries.IdentityProvider;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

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
public sealed partial class OidcClientController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IOptions<CentralFederationOptions>? _federationOptions;
    private readonly IOptions<TenancySettings>? _tenancySettings;
    private readonly IExternalAuthStateStore? _stateStore;
    private readonly IExternalAuthHandoffStore? _handoffStore;
    private readonly IExternalRedirectUriValidator? _redirectUriValidator;
    private readonly IConfiguration? _configuration;
    private readonly ITenantOriginOwnershipValidator? _tenantOriginOwnershipValidator;

    /// <summary>
    /// Initializes a new instance of <see cref="OidcClientController"/>.
    /// </summary>
    public OidcClientController(
        ISender mediator,
        IOptions<CentralFederationOptions>? federationOptions = null,
        IOptions<TenancySettings>? tenancySettings = null,
        IExternalAuthStateStore? stateStore = null,
        IExternalAuthHandoffStore? handoffStore = null,
        IExternalRedirectUriValidator? redirectUriValidator = null,
        IConfiguration? configuration = null,
        ITenantOriginOwnershipValidator? tenantOriginOwnershipValidator = null
    )
    {
        _mediator = mediator;
        _federationOptions = federationOptions;
        _tenancySettings = tenancySettings;
        _stateStore = stateStore;
        _handoffStore = handoffStore;
        _redirectUriValidator = redirectUriValidator;
        _configuration = configuration;
        _tenantOriginOwnershipValidator = tenantOriginOwnershipValidator;
    }

    /// <summary>
    /// Get available login providers for the admin login page.
    /// Returns providers enabled for admins in the current tenant scope.
    /// No secrets or internal configuration are exposed.
    /// </summary>
    [HttpGet("providers/admin")]
    [AllowAnonymous]
    [EnableRateLimiting("public-discovery")]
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
    [EnableRateLimiting("public-discovery")]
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
        var useCentral = _federationOptions?.Value.IsCentralOidcCallbackActive ?? false;
        var apiBase = _configuration?["Saml:SpBaseUrl"]?.Trim().TrimEnd('/');
        var canonicalCallback = !string.IsNullOrEmpty(apiBase)
            ? $"{apiBase}/api/v1/auth/oidc/callback"
            : $"{Request.Scheme}://{Request.Host}/api/v1/auth/oidc/callback";

        var callbackUrl = useCentral
            ? canonicalCallback
            : (request.RedirectUri ?? $"{Request.Scheme}://{Request.Host}/api/v1/auth/oidc/callback");

        var returnOrigin = request.ReturnOrigin;
        if (
            useCentral
            && string.IsNullOrWhiteSpace(returnOrigin)
            && !string.IsNullOrWhiteSpace(request.RedirectUri)
            && Uri.TryCreate(request.RedirectUri, UriKind.Absolute, out var redirectUri)
        )
        {
            returnOrigin = redirectUri.GetLeftPart(UriPartial.Authority);
        }

        var result = await _mediator.Send(
            new InitiateOidcChallengeCommand(
                request.ProviderId,
                callbackUrl,
                returnOrigin,
                request.ReturnPath,
                request.TargetTenantId,
                request.TargetTenantCode,
                request.StaySignedIn
            ),
            ct
        );
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        if (useCentral || result.Value.CodeVerifier is null)
        {
            return this.ToIdempotentOkResult(
                result,
                new
                {
                    authorizationUrl = result.Value.AuthorizationUrl,
                    state = result.Value.State,
                }
            );
        }

        return this.ToIdempotentOkResult(
            result,
            new
            {
                authorizationUrl = result.Value.AuthorizationUrl,
                codeVerifier = result.Value.CodeVerifier,
                state = result.Value.State,
            }
        );
    }

    /// <summary>
    /// Handle SSO callback — consumes the server-side state ticket, exchanges the auth code for user information,
    /// finds or links the admin/user, and generates a JWT session (or a pending second-factor ticket).
    /// Link-purpose tickets (Sudo-gated) attach the identity to the admin recorded in the ticket and issue no tokens.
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
        Guid? authenticatedCallerId = null;
        if (User?.Identity?.IsAuthenticated == true)
        {
            var rawCallerId =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
            if (Guid.TryParse(rawCallerId, out var parsedCallerId))
                authenticatedCallerId = parsedCallerId;
        }

        var result = await _mediator.Send(
            new ProcessOidcCallbackCommand(
                request.ProviderId,
                request.Code,
                request.CodeVerifier,
                request.State,
                callbackUrl,
                ip,
                request.StaySignedIn,
                RequireAuthenticatedLinkCaller: true,
                AuthenticatedCallerId: authenticatedCallerId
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
            return this.ToIdempotentOkResult(
                result,
                new
                {
                    requiresWorkspaceSelection = true,
                    availableWorkspaces = authResult.AvailableWorkspaces,
                    token = authResult.Token,
                    providerName = authResult.ProviderName,
                    email = authResult.Email,
                    providerKey = authResult.ProviderKey,
                    identityProviderId = authResult.IdentityProviderId,
                    staySignedIn = authResult.StaySignedIn,
                }
            );
        }

        return this.ToIdempotentOkResult(result, ToSessionBody(authResult));
    }

    /// <summary>
    /// Complete workspace selection for OIDC login.
    /// Exchanges a short-lived, single-use OIDC session token and the selected workspace ID for JWT tokens
    /// (or a pending second-factor ticket). An empty <c>tenantId</c> selects the Platform workspace;
    /// a non-empty value that cannot be decrypted is rejected with 422.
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

        return this.ToIdempotentOkResult(result, ToSessionBody(result.Value));
    }
}
