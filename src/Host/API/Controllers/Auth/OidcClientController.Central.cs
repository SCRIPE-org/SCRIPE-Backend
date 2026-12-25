using Core.Application.Authorization;
using Core.Application.Common;
using global::Identity.Application.Abstractions;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.Services;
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

        SetNoStoreHeaders();
        var presentedTxNonce = ReadAndExpireOidcTxCookie();

        if (!string.IsNullOrWhiteSpace(error))
        {
            var consumed =
                !string.IsNullOrWhiteSpace(state) && _stateStore is not null
                    ? await _stateStore.ConsumeAsync(state.Trim(), ct)
                    : null;
            var safeOrigin = await ResolveSafeOriginAsync(consumed?.ReturnOrigin, ct);
            if (!IsValidPresentedTxNonce(consumed, presentedTxNonce))
                return Redirect(BuildErrorRedirectUrl(safeOrigin, "sso_csrf_failed", state));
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
            if (!IsValidPresentedTxNonce(consumed, presentedTxNonce))
                return Redirect(BuildErrorRedirectUrl(safeOrigin, "sso_csrf_failed", state));
            return Redirect(BuildErrorRedirectUrl(safeOrigin, "invalid_callback_request", state));
        }

        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var trimmedState = state.Trim();
        var result = await _mediator.Send(
            new ProcessOidcCallbackCommand(
                ProviderId: string.Empty,
                Code: code.Trim(),
                CodeVerifier: null,
                State: trimmedState,
                CallbackUrl: string.Empty,
                IpAddress: ip,
                CentralStateOnly: true,
                DeferLinkCommit: _handoffStore is not null,
                PresentedApiTxNonce: presentedTxNonce
            ),
            ct
        );

        var fallbackOriginCandidate = _stateStore is not null
            ? await _stateStore.ConsumeFallbackOriginAsync(trimmedState, ct)
            : null;

        if (!result.IsSuccess)
        {
            var fallbackOrigin = await ResolveSafeOriginAsync(fallbackOriginCandidate, ct);
            return Redirect(
                BuildErrorRedirectUrl(fallbackOrigin, MapSafeFailureCode(result.Error), state)
            );
        }

        var authResult = result.Value;
        var verifiedOrigin = await ResolveSafeOriginAsync(authResult.ReturnOrigin, ct);

        if (authResult.NoLinkedAccount)
            return Redirect(BuildErrorRedirectUrl(verifiedOrigin, "no_linked_account", state));

        if (
            !authResult.RequiresWorkspaceSelection
            && Uri.TryCreate(verifiedOrigin, UriKind.Absolute, out var verifiedOriginUri)
        )
        {
            var ownershipError = _tenantOriginOwnershipValidator is not null
                ? await _tenantOriginOwnershipValidator.ValidateAsync(
                    verifiedOriginUri,
                    authResult.TargetTenantId,
                    authResult.TargetTenantCode,
                    ct
                )
                : await PostMfaHandoffHelper.ValidateTenantOriginOwnershipAsync(
                    verifiedOriginUri,
                    authResult.TargetTenantId,
                    authResult.TargetTenantCode,
                    null,
                    ct,
                    _tenancySettings?.Value
                );
            if (ownershipError is not null)
            {
                return Redirect(
                    BuildErrorRedirectUrl(
                        ResolveAuthBaseUrl(),
                        "cross_tenant_origin_forbidden",
                        state
                    )
                );
            }
        }

        if (_handoffStore is null)
            return Redirect(BuildErrorRedirectUrl(verifiedOrigin, "handoff_unavailable", state));

        var isLink = authResult.Linked;
        var needsContinuation = authResult.RequiresWorkspaceSelection || authResult.Requires2FA;
        var sanitizedReturnPath = ReturnPathSanitizer.Sanitize(
            authResult.ReturnPath,
            isLink ? "/account/security" : "/"
        );

        var pendingExternalLink =
            isLink
            && authResult.DeferExternalLinkCommit
            && authResult.ExpectedLinkAdminId.HasValue
            && authResult.RawIdentityProviderId.HasValue
                ? new ExternalAuthPendingLinkData(
                    authResult.ExpectedLinkAdminId.Value,
                    authResult.RawIdentityProviderId.Value,
                    authResult.ProviderName ?? string.Empty,
                    authResult.ProviderKey ?? string.Empty,
                    authResult.Email,
                    authResult.Name
                )
                : null;

        if (!AccountPrincipalTypes.IsValidFamily(authResult.Type))
            return Redirect(BuildErrorRedirectUrl(verifiedOrigin, "invalid_principal_type", state));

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
                PendingExternalLink = pendingExternalLink,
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
                BrowserBindingHash = isLink ? null : authResult.BrowserBindingHash,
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
}
