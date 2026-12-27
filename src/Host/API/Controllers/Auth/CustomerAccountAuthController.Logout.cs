using API.Security;
using Core.Application.Authorization;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.DTOs.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

public sealed partial class CustomerAccountAuthController
{
    /// <summary>
    /// User logout (invalidate refresh token and evict session cookies honoring <c>LogoutScope</c>).
    /// </summary>
    [HttpPost("logout")]
    [AllowAnonymous]
    [EnableRateLimiting("token-refresh")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest? request = null)
    {
        var refreshToken = ResolveRefreshToken(request?.RefreshToken);

        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            await _mediator.Send(new RevokeRefreshTokenCommand(refreshToken));
        }
        if (
            User?.Identity?.IsAuthenticated == true
            && AccountPrincipalTypes.TryReadSessionPrincipal(User, out var isOperationalUser)
            && !isOperationalUser
        )
        {
            var jtiClaims = User.FindAll(
                    System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Jti
                )
                .ToArray();
            var jti = jtiClaims is [var jtiClaim] ? jtiClaim.Value : null;
            var revocationCache =
                HttpContext?.RequestServices?.GetService<Core.Application.Abstractions.IAccountRevocationCache>();
            if (!string.IsNullOrWhiteSpace(jti) && revocationCache is not null)
            {
                var jwtService =
                    HttpContext?.RequestServices?.GetService<global::Identity.Application.Abstractions.IJwtService>();
                var expiryMinutes = jwtService?.ExpiryMinutes is > 0
                    ? jwtService.ExpiryMinutes
                    : 30;
                await revocationCache.MarkJtiRevokedAsync(
                    jti,
                    TimeSpan.FromMinutes(expiryMinutes),
                    HttpContext!.RequestAborted
                );
            }
        }

        if (HttpContext is not null && Response is not null)
        {
            var requestedLogoutScope =
                request?.LogoutScope ?? Request?.Query["logoutScope"].FirstOrDefault();
            var clearOidcSession = AuthLogoutScopeHelper.ShouldClearOidcSession(
                requestedLogoutScope,
                _federationOptions
            );
            HttpContext.Items[AuthLogoutScopeHelper.ClearOidcSessionItemKey] = clearOidcSession;

            var hostEnv =
                HttpContext.RequestServices?.GetService(
                    typeof(Microsoft.Extensions.Hosting.IHostEnvironment)
                ) as Microsoft.Extensions.Hosting.IHostEnvironment;
            var isDev = string.Equals(
                hostEnv?.EnvironmentName,
                Microsoft.Extensions.Hosting.Environments.Development,
                StringComparison.OrdinalIgnoreCase
            );
            var refreshCookieName =
                _brandingOptions?.Value?.RefreshTokenCookie ?? "scr_refresh_token";
            var oidcCookieName = _brandingOptions?.Value?.OidcSessionCookie ?? "scr.oidc.session";
            Core.Infrastructure.Security.AuthCookiePolicy.ClearSessionCookies(
                Response,
                HttpContext,
                isDev,
                refreshCookieName,
                oidcCookieName,
                clearOidcSession: clearOidcSession
            );
        }

        return NoContent();
    }
}
