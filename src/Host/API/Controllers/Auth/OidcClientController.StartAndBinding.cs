using Core.Application.Common;
using global::Identity.Application.Abstractions;
using global::Identity.Application.Commands.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Top-level OIDC initiation (<c>GET /api/v1/auth/oidc/start</c>), API transaction cookie binding
/// (<c>__Host-scripe_oidc_tx</c>), and shared central callback URL resolution for <see cref="OidcClientController"/>.
/// </summary>
public sealed partial class OidcClientController
{
    private const string HostOidcTxCookieName = "__Host-scripe_oidc_tx";
    private const string DevHttpOidcTxCookieName = "scripe_oidc_tx";

    /// <summary>
    /// Top-level browser initiation endpoint for central OIDC authentication (<c>GET /api/v1/auth/oidc/start</c>).
    /// Validates the first-party <paramref name="browserBindingHash"/>, binds a CSPRNG API transaction nonce
    /// in the <c>__Host-scripe_oidc_tx</c> cookie, and <c>302</c>-redirects the browser to the IdP authorization URL.
    /// </summary>
    [HttpGet("start")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Start(
        [FromQuery] string? providerId,
        [FromQuery] string? redirectUri = null,
        [FromQuery] string? returnOrigin = null,
        [FromQuery] string? returnPath = null,
        [FromQuery] string? targetTenantId = null,
        [FromQuery] string? targetTenantCode = null,
        [FromQuery] bool staySignedIn = false,
        [FromQuery] string? browserBindingHash = null,
        CancellationToken ct = default
    )
    {
        SetNoStoreHeaders();

        if (!(_federationOptions?.Value.IsCentralOidcCallbackActive ?? false))
            return NotFound();

        var safeErrorOrigin = await ResolveSafeOriginFromCandidatesAsync(
            returnOrigin,
            redirectUri,
            ct
        );

        if (string.IsNullOrWhiteSpace(providerId))
            return Redirect(BuildErrorRedirectUrl(safeErrorOrigin, "invalid_provider", null));

        var bindingHash = browserBindingHash?.Trim();
        if (!ExternalAuthTokenHash.IsValidSha256Base64Url(bindingHash))
            return Redirect(BuildErrorRedirectUrl(safeErrorOrigin, "sso_csrf_failed", null));

        var (callbackUrl, resolvedReturnOrigin) = ResolveChallengeCallbackAndOrigin(
            useCentral: true,
            redirectUri,
            returnOrigin
        );
        if (string.IsNullOrWhiteSpace(resolvedReturnOrigin))
            resolvedReturnOrigin = ResolveAuthBaseUrl();

        var apiTxNonce = ExternalAuthTokenHash.NewToken();
        var apiTxNonceHash = ExternalAuthTokenHash.HashBase64Url(apiTxNonce);

        var result = await _mediator.Send(
            new InitiateOidcChallengeCommand(
                providerId.Trim(),
                callbackUrl,
                resolvedReturnOrigin,
                returnPath,
                targetTenantId,
                targetTenantCode,
                staySignedIn,
                BrowserBindingHash: bindingHash,
                ApiTxNonceHash: apiTxNonceHash
            ),
            ct
        );
        if (!result.IsSuccess)
            return Redirect(
                BuildErrorRedirectUrl(safeErrorOrigin, MapSafeFailureCode(result.Error), null)
            );

        AppendOidcTxCookie(apiTxNonce);
        return Redirect(result.Value.AuthorizationUrl);
    }

    private (string CallbackUrl, string? ReturnOrigin) ResolveChallengeCallbackAndOrigin(
        bool useCentral,
        string? requestRedirectUri,
        string? requestReturnOrigin
    )
    {
        var apiBase = _configuration?["Saml:SpBaseUrl"]?.Trim().TrimEnd('/');
        var canonicalCallback = !string.IsNullOrEmpty(apiBase)
            ? $"{apiBase}/api/v1/auth/oidc/callback"
            : $"{Request.Scheme}://{Request.Host}/api/v1/auth/oidc/callback";

        var callbackUrl = useCentral
            ? canonicalCallback
            : (
                requestRedirectUri ?? $"{Request.Scheme}://{Request.Host}/api/v1/auth/oidc/callback"
            );

        var returnOrigin = requestReturnOrigin;
        if (
            useCentral
            && string.IsNullOrWhiteSpace(returnOrigin)
            && !string.IsNullOrWhiteSpace(requestRedirectUri)
            && Uri.TryCreate(requestRedirectUri, UriKind.Absolute, out var redirectUri)
        )
        {
            returnOrigin = redirectUri.GetLeftPart(UriPartial.Authority);
        }

        return (callbackUrl, returnOrigin);
    }

    private async Task<string> ResolveSafeOriginFromCandidatesAsync(
        string? returnOrigin,
        string? redirectUri,
        CancellationToken ct
    )
    {
        if (
            !string.IsNullOrWhiteSpace(returnOrigin)
            && Uri.TryCreate(returnOrigin, UriKind.Absolute, out _)
            && _redirectUriValidator is not null
            && await _redirectUriValidator.IsAllowedAsync(returnOrigin, ct)
        )
        {
            return new Uri(returnOrigin).GetLeftPart(UriPartial.Authority);
        }

        if (
            !string.IsNullOrWhiteSpace(redirectUri)
            && Uri.TryCreate(redirectUri, UriKind.Absolute, out var redirectUriObj)
        )
        {
            var authority = redirectUriObj.GetLeftPart(UriPartial.Authority);
            if (
                _redirectUriValidator is not null
                && await _redirectUriValidator.IsAllowedAsync(authority, ct)
            )
            {
                return authority;
            }
        }

        return ResolveAuthBaseUrl();
    }

    private void SetNoStoreHeaders()
    {
        Response.Headers.CacheControl = "no-store, no-cache";
        Response.Headers.Pragma = "no-cache";
    }

    private void AppendOidcTxCookie(string apiTxNonce)
    {
        var isDevPlainHttp = IsDevPlainHttp();
        var cookieName = isDevPlainHttp ? DevHttpOidcTxCookieName : HostOidcTxCookieName;
        Response.Cookies.Append(
            cookieName,
            apiTxNonce,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = !isDevPlainHttp,
                SameSite = SameSiteMode.Lax,
                Path = "/",
                MaxAge = TimeSpan.FromMinutes(10),
                IsEssential = true,
            }
        );
    }

    private string? ReadAndExpireOidcTxCookie()
    {
        var hasHost = Request.Cookies.TryGetValue(HostOidcTxCookieName, out var hostValue);
        var hasDev = Request.Cookies.TryGetValue(DevHttpOidcTxCookieName, out var devValue);
        var isDevPlainHttp = IsDevPlainHttp();

        if (hasHost)
            ExpireOidcTxCookie(HostOidcTxCookieName, secure: true);

        if (hasDev)
            ExpireOidcTxCookie(DevHttpOidcTxCookieName, secure: Request.IsHttps);

        var raw = hasHost ? hostValue : (isDevPlainHttp && hasDev ? devValue : null);
        return string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();
    }

    private void ExpireOidcTxCookie(string cookieName, bool secure) =>
        Response.Cookies.Append(
            cookieName,
            string.Empty,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = secure,
                SameSite = SameSiteMode.Lax,
                Path = "/",
                MaxAge = TimeSpan.Zero,
                Expires = DateTimeOffset.UnixEpoch,
                IsEssential = true,
            }
        );

    private bool IsDevPlainHttp()
    {
        if (HttpContext?.Request.IsHttps ?? false)
            return false;

        var env = HttpContext?.RequestServices?.GetService<IHostEnvironment>();
        return env?.IsDevelopment() ?? false;
    }

    private static bool IsValidPresentedTxNonce(
        ExternalAuthStateTicket? consumedTicket,
        string? presentedTxNonce
    ) =>
        consumedTicket?.ApiTxNonceHash is null
        || ExternalAuthTokenHash.VerifyBindingHash(consumedTicket.ApiTxNonceHash, presentedTxNonce);
}
