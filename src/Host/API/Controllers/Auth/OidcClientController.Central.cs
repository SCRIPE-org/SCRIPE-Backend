using Core.Application.Common;
using global::Identity.Application.Abstractions;
using global::Identity.Application.Commands.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Central GET callback redirect handling and session response formatting for
/// <see cref="OidcClientController"/>.
/// </summary>
public sealed partial class OidcClientController
{
    private const string CentralContinuePath = "/sso/continue";
    private const string CentralCallbackPath = "/sso/callback";

    private static readonly HashSet<string> AllowedIdpErrorCodes = new(StringComparer.Ordinal)
    {
        "access_denied",
        "invalid_request",
        "unauthorized_client",
        "unsupported_response_type",
        "invalid_scope",
        "server_error",
        "temporarily_unavailable",
        "login_required",
        "consent_required",
        "interaction_required",
    };

    /// <summary>
    /// Central OIDC GET callback on <c>api.scripe.org</c> (<c>GAP-01</c>).
    /// Consumes server-side <see cref="ExternalAuthStateTicket"/> (never client PKCE verifiers or
    /// provider IDs), executes callback handling, and redirects via <c>302 Found</c> to either
    /// <c>{AuthBaseUrl}/sso/continue</c> (workspace picker / 2FA) or <c>{verifiedReturnOrigin}/sso/callback</c>
    /// carrying only opaque single-use <c>code</c> + <c>state</c> (or safe <c>error_code</c>).
    /// </summary>
    [HttpGet("callback")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CallbackGet(
        [FromQuery] string? code,
        [FromQuery] string? state,
        [FromQuery] string? error,
        [FromQuery(Name = "error_description")] string? errorDescription,
        CancellationToken ct = default
    )
    {
        _ = errorDescription; // Never reflect untrusted raw IdP descriptions into redirects.

        if (!(_federationOptions?.Value.IsCentralOidcCallbackActive ?? false))
            return NotFound();

        if (!string.IsNullOrWhiteSpace(error))
        {
            var consumed =
                !string.IsNullOrWhiteSpace(state) && _stateStore is not null
                    ? await _stateStore.ConsumeAsync(state.Trim(), ct)
                    : null;
            var safeOrigin = await ResolveSafeOriginAsync(consumed?.ReturnOrigin, ct);
            var safeError = MapSafeIdpError(error);
            return Redirect(BuildErrorRedirectUrl(safeOrigin, safeError, state));
        }

        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(state))
        {
            var consumed =
                !string.IsNullOrWhiteSpace(state) && _stateStore is not null
                    ? await _stateStore.ConsumeAsync(state.Trim(), ct)
                    : null;
            var safeOrigin = await ResolveSafeOriginAsync(consumed?.ReturnOrigin, ct);
            return Redirect(BuildErrorRedirectUrl(safeOrigin, "invalid_callback_request", state));
        }

        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _mediator.Send(
            new ProcessOidcCallbackCommand(
                ProviderId: string.Empty,
                Code: code.Trim(),
                CodeVerifier: null,
                State: state.Trim(),
                CallbackUrl: string.Empty,
                IpAddress: ip,
                CentralStateOnly: true
            ),
            ct
        );

        if (!result.IsSuccess)
        {
            var fallbackOrigin = await ResolveSafeOriginAsync(null, ct);
            return Redirect(
                BuildErrorRedirectUrl(fallbackOrigin, MapSafeFailureCode(result.Error), state)
            );
        }

        var authResult = result.Value;
        var verifiedOrigin = await ResolveSafeOriginAsync(authResult.ReturnOrigin, ct);

        if (authResult.NoLinkedAccount)
            return Redirect(BuildErrorRedirectUrl(verifiedOrigin, "no_linked_account", state));

        if (_handoffStore is null)
            return Redirect(BuildErrorRedirectUrl(verifiedOrigin, "handoff_unavailable", state));

        var isLink = authResult.Linked;
        var needsContinuation = authResult.RequiresWorkspaceSelection || authResult.Requires2FA;
        var sanitizedReturnPath = ReturnPathSanitizer.Sanitize(
            authResult.ReturnPath,
            isLink ? "/account/security" : "/"
        );

        var handoff = await _handoffStore.CreateAsync(
            new ExternalAuthHandoffTicket
            {
                State = ExternalAuthTokenHash.NewToken(),
                Protocol = "oidc",
                Purpose = isLink ? ExternalAuthPurposes.Link : ExternalAuthPurposes.Login,
                ReturnOrigin = verifiedOrigin,
                ReturnPath = sanitizedReturnPath,
                TargetTenantId = authResult.TargetTenantId,
                TargetTenantCode = authResult.TargetTenantCode,
                StaySignedIn = authResult.StaySignedIn,
                PrincipalType = authResult.Type,
                ExpectedLinkAdminId = isLink ? authResult.ExpectedLinkAdminId : null,
                Linked = isLink,
                ProviderName = authResult.ProviderName,
                Email = authResult.Email,
                ProviderKey = authResult.ProviderKey,
                IdentityProviderId = authResult.IdentityProviderId,
                RequiresWorkspaceSelection = authResult.RequiresWorkspaceSelection,
                WorkspaceSelectionToken = authResult.Token,
                AvailableWorkspaces = authResult.AvailableWorkspaces,
                Requires2FA = authResult.Requires2FA,
                TwoFactorPendingToken = authResult.TwoFactorPendingToken,
                AccessToken = isLink ? null : authResult.AccessToken,
                RefreshToken = isLink ? null : authResult.RefreshToken,
                ExpiresAt = isLink ? null : authResult.ExpiresAt,
                SubscriptionStatus = isLink ? null : authResult.SubscriptionStatus,
                GracePhase = isLink ? null : authResult.GracePhase,
                EditionName = isLink ? null : authResult.EditionName,
                MustChangePassword = !isLink && authResult.MustChangePassword,
                RequireMfaEnrollment = !isLink && authResult.RequireMfaEnrollment,
            },
            ct
        );

        var targetBase = needsContinuation ? ResolveAuthBaseUrl() : verifiedOrigin;
        var targetPath = needsContinuation ? CentralContinuePath : CentralCallbackPath;
        return Redirect(
            $"{targetBase}{targetPath}?code={Uri.EscapeDataString(handoff.Code)}&state={Uri.EscapeDataString(handoff.State)}"
        );
    }

    private string ResolveAuthBaseUrl() =>
        _tenancySettings?.Value.GetEffectiveAuthBaseUrl()
        ?? _configuration?["Tenancy:AuthBaseUrl"]?.Trim().TrimEnd('/')
        ?? _configuration?["Tenancy:FrontendBaseUrl"]?.Trim().TrimEnd('/')
        ?? "http://localhost:3000";

    private async Task<string> ResolveSafeOriginAsync(string? candidate, CancellationToken ct)
    {
        if (
            !string.IsNullOrWhiteSpace(candidate)
            && Uri.TryCreate(candidate, UriKind.Absolute, out var uri)
            && _redirectUriValidator is not null
            && await _redirectUriValidator.IsAllowedAsync(candidate, ct)
        )
        {
            return uri.GetLeftPart(UriPartial.Authority);
        }

        return ResolveAuthBaseUrl();
    }

    private static string BuildErrorRedirectUrl(string origin, string errorCode, string? state)
    {
        var baseRedirect =
            $"{origin.TrimEnd('/')}{CentralCallbackPath}?error_code={Uri.EscapeDataString(errorCode)}";
        if (string.IsNullOrWhiteSpace(state) || state.Length > 256)
            return baseRedirect;

        return $"{baseRedirect}&state={Uri.EscapeDataString(state.Trim())}";
    }

    private static string MapSafeIdpError(string rawError)
    {
        var normalized = rawError.Trim().ToLowerInvariant();
        return AllowedIdpErrorCodes.Contains(normalized) ? normalized : "idp_error";
    }

    private static string MapSafeFailureCode(Error error) =>
        error.Code switch
        {
            ErrorCodes.AccountLocked => "account_locked",
            ErrorCodes.AccountDeactivated => "account_deactivated",
            ErrorCodes.InvalidCredentials => "invalid_credentials",
            ErrorCodes.InvalidId => "invalid_provider",
            _ => "oidc_callback_failed",
        };

    /// <summary>
    /// Shapes the session/second-factor/link outcome. <c>refreshToken</c> and <c>staySignedIn</c> are consumed and
    /// stripped by <c>CookieAuthMiddleware</c> (httpOnly cookie); a pending second factor carries
    /// <c>twoFactorPendingToken</c> and no tokens; a link carries <c>linked = true</c> and no tokens.
    /// </summary>
    private static object ToSessionBody(
        Identity.Application.Commands.Auth.OidcAuthResult authResult
    )
    {
        if (authResult.Linked)
        {
            return new
            {
                linked = true,
                providerName = authResult.ProviderName,
                email = authResult.Email,
            };
        }

        if (authResult.HandoffCode is not null)
        {
            return new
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
                requires2FA = authResult.Requires2FA,
                twoFactorPendingToken = authResult.TwoFactorPendingToken,
                staySignedIn = authResult.StaySignedIn,
                mustChangePassword = authResult.MustChangePassword,
                requireMfaEnrollment = authResult.RequireMfaEnrollment,
                handoffCode = authResult.HandoffCode,
                handoffState = authResult.HandoffState,
                returnOrigin = authResult.ReturnOrigin,
                returnPath = authResult.ReturnPath,
            };
        }

        return new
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
            requires2FA = authResult.Requires2FA,
            twoFactorPendingToken = authResult.TwoFactorPendingToken,
            staySignedIn = authResult.StaySignedIn,
            mustChangePassword = authResult.MustChangePassword,
            requireMfaEnrollment = authResult.RequireMfaEnrollment,
        };
    }
}
