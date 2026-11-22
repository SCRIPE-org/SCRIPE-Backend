using Microsoft.AspNetCore.Http;

namespace Core.Infrastructure.Security;

/// <summary>
/// Resolves consistent <see cref="CookieOptions"/> security attributes (<c>SameSite</c> and
/// <c>Secure</c>) across cookie issuance (<c>Append</c>) and eviction (<c>Delete</c>) so browser
/// cookies are retained on <c>*.localhost</c> development subdomains while preserving strict
/// Staging/Production and bare HTTP <c>localhost</c> development policies.
/// </summary>
public static class AuthCookiePolicy
{
    private const string LocalhostSubdomainSuffix = ".localhost";

    /// <summary>
    /// Determines whether the incoming HTTP request originates from a <c>*.localhost</c> subdomain
    /// using the <c>Origin</c> header (or <c>Referer</c> header when <c>Origin</c> is absent).
    /// Chromium treats <c>*.localhost</c> as a Potentially Trustworthy Origin supporting
    /// <c>SameSite=None; Secure</c>.
    /// </summary>
    /// <param name="request">The incoming HTTP request.</param>
    /// <returns>
    /// <c>true</c> when the resolved <c>Origin</c> or <c>Referer</c> host is a strict
    /// <c>*.localhost</c> subdomain over HTTP or HTTPS without embedded credentials; otherwise
    /// <c>false</c>.
    /// </returns>
    public static bool IsLocalhostSubdomainRequest(HttpRequest? request)
    {
        var host = TryResolveOriginOrRefererHost(request);
        return host is not null
            && host.EndsWith(LocalhostSubdomainSuffix, StringComparison.OrdinalIgnoreCase)
            && host.Length > LocalhostSubdomainSuffix.Length;
    }

    /// <summary>
    /// Resolves the <see cref="SameSiteMode"/> and <c>Secure</c> attribute values for an
    /// authentication or session cookie given the active request context and environment.
    /// </summary>
    /// <param name="httpContext">The active <see cref="HttpContext"/>, if available.</param>
    /// <param name="isDevelopment"><c>true</c> when running in the Development environment.</param>
    /// <param name="preserveHttpsSecureInDev">
    /// When <c>true</c>, retains <c>Secure = true</c> on HTTPS requests in Development even when the
    /// request does not originate from a <c>*.localhost</c> subdomain.
    /// </param>
    /// <returns>
    /// A tuple containing the resolved <see cref="SameSiteMode"/> and <c>Secure</c> attribute values.
    /// </returns>
    public static (SameSiteMode SameSite, bool Secure) ResolveCookieSecurity(
        HttpContext? httpContext,
        bool isDevelopment,
        bool preserveHttpsSecureInDev = false
    )
    {
        if (!isDevelopment)
        {
            return (SameSiteMode.None, true);
        }

        if (IsLocalhostSubdomainRequest(httpContext?.Request))
        {
            return (SameSiteMode.None, true);
        }

        var secure = preserveHttpsSecureInDev && (httpContext?.Request.IsHttps ?? false);
        return (SameSiteMode.Lax, secure);
    }

    /// <summary>
    /// Creates <see cref="CookieOptions"/> with <c>HttpOnly = true</c>, the requested path and max
    /// age, and consistent environment/subdomain-aware <c>SameSite</c> and <c>Secure</c> flags.
    /// </summary>
    /// <param name="httpContext">The active <see cref="HttpContext"/>, if available.</param>
    /// <param name="isDevelopment"><c>true</c> when running in the Development environment.</param>
    /// <param name="path">The cookie path scope (e.g., <c>"/"</c> or <c>"/api"</c>).</param>
    /// <param name="maxAge">Optional cookie max-age duration.</param>
    /// <param name="preserveHttpsSecureInDev">
    /// When <c>true</c>, retains <c>Secure = true</c> on HTTPS requests in Development.
    /// </param>
    /// <returns>
    /// A configured <see cref="CookieOptions"/> instance suitable for both <c>Append</c> and
    /// <c>Delete</c> operations.
    /// </returns>
    public static CookieOptions CreateHttpOnlyCookieOptions(
        HttpContext? httpContext,
        bool isDevelopment,
        string path = "/",
        TimeSpan? maxAge = null,
        bool preserveHttpsSecureInDev = false
    )
    {
        var (sameSite, secure) = ResolveCookieSecurity(
            httpContext,
            isDevelopment,
            preserveHttpsSecureInDev
        );

        return new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = sameSite,
            Path = path,
            MaxAge = maxAge,
        };
    }

    /// <summary>
    /// Applies the resolved <c>SameSite</c> and <c>Secure</c> attributes onto an existing
    /// <see cref="CookieOptions"/> instance (such as ASP.NET Core cookie authentication events).
    /// </summary>
    /// <param name="cookieOptions">The <see cref="CookieOptions"/> instance to update.</param>
    /// <param name="httpContext">The active <see cref="HttpContext"/>, if available.</param>
    /// <param name="isDevelopment"><c>true</c> when running in the Development environment.</param>
    /// <param name="preserveHttpsSecureInDev">
    /// When <c>true</c>, retains <c>Secure = true</c> on HTTPS requests in Development.
    /// </param>
    public static void ApplyCookieSecurity(
        CookieOptions cookieOptions,
        HttpContext? httpContext,
        bool isDevelopment,
        bool preserveHttpsSecureInDev = false
    )
    {
        ArgumentNullException.ThrowIfNull(cookieOptions);

        var (sameSite, secure) = ResolveCookieSecurity(
            httpContext,
            isDevelopment,
            preserveHttpsSecureInDev
        );
        cookieOptions.SameSite = sameSite;
        cookieOptions.Secure = secure;
    }

    private static string? TryResolveOriginOrRefererHost(HttpRequest? request)
    {
        if (request is null)
        {
            return null;
        }

        var originValues = request.Headers.Origin;
        if (originValues.Count > 1)
        {
            return null;
        }

        if (originValues.Count == 1 && !string.IsNullOrWhiteSpace(originValues[0]))
        {
            return TryExtractHttpHost(originValues[0]);
        }

        var refererValues = request.Headers.Referer;
        if (refererValues.Count == 1 && !string.IsNullOrWhiteSpace(refererValues[0]))
        {
            return TryExtractHttpHost(refererValues[0]);
        }

        return null;
    }

    private static string? TryExtractHttpHost(string? rawHeaderValue)
    {
        if (
            string.IsNullOrWhiteSpace(rawHeaderValue)
            || !Uri.TryCreate(rawHeaderValue.Trim(), UriKind.Absolute, out var uri)
            || !string.IsNullOrEmpty(uri.UserInfo)
        )
        {
            return null;
        }

        if (
            !string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
        )
        {
            return null;
        }

        return uri.Host;
    }
}
