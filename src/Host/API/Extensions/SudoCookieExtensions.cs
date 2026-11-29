using Core.Infrastructure.Security;
using Microsoft.AspNetCore.Http;

namespace API.Extensions;

/// <summary>
/// Manages the short-lived, session-bound <c>HttpOnly</c> Sudo step-up cookie (<c>scripe_sudo_token</c>)
/// so full page reloads preserve verified Sudo elevation across <c>/api/*</c> mutations without
/// exposing the HMAC-signed Sudo ticket to browser <c>localStorage</c> or <c>sessionStorage</c>.
/// </summary>
internal static class SudoCookieExtensions
{
    internal const string SudoCookieName = "scripe_sudo_token";
    internal const string SudoCookiePath = "/api";

    /// <summary>
    /// Appends the <c>scripe_sudo_token</c> <c>HttpOnly</c> cookie scoped to <c>/api</c> with
    /// expiration aligned to <paramref name="expiresAtUtc"/>.
    /// </summary>
    internal static void SetSudoCookie(
        this HttpResponse? response,
        HttpContext? httpContext,
        string sudoToken,
        DateTime expiresAtUtc
    )
    {
        if (
            response is null
            || httpContext is null
            || response.HasStarted
            || string.IsNullOrWhiteSpace(sudoToken)
        )
        {
            return;
        }

        var options = BuildSudoCookieOptions(httpContext);
        options.Expires = new DateTimeOffset(DateTime.SpecifyKind(expiresAtUtc, DateTimeKind.Utc));
        response.Cookies.Append(SudoCookieName, sudoToken, options);
    }

    /// <summary>
    /// Immediately clears the <c>scripe_sudo_token</c> cookie using matching path and security attributes.
    /// </summary>
    internal static void ClearSudoCookie(this HttpResponse? response, HttpContext? httpContext)
    {
        if (response is null || httpContext is null || response.HasStarted)
        {
            return;
        }

        response.Cookies.Delete(SudoCookieName, BuildSudoCookieOptions(httpContext));
    }

    private static CookieOptions BuildSudoCookieOptions(HttpContext httpContext)
    {
        var env =
            (IHostEnvironment?)httpContext.RequestServices?.GetService<IWebHostEnvironment>()
            ?? httpContext.RequestServices?.GetService<IHostEnvironment>();
        var isDevelopment = env?.IsDevelopment() ?? !httpContext.Request.IsHttps;

        // Match CookieAuthMiddleware: Lax over HTTP localhost dev, None+Secure on *.localhost dev subdomains or cross-origin HTTPS.
        return AuthCookiePolicy.CreateHttpOnlyCookieOptions(
            httpContext,
            isDevelopment,
            path: SudoCookiePath,
            preserveHttpsSecureInDev: true
        );
    }
}
