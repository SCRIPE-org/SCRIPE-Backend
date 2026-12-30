using System.Text.Json;
using System.Text.RegularExpressions;
using API.Extensions;
using Core.Infrastructure.Security;
using Identity.Application.Options;
using Microsoft.Extensions.Options;

namespace API.Middleware;

/// <summary>
/// httpOnly cookie and authenticated S2S session relay middleware for secure refresh token
/// delivery across first-party custom domains and canonical platform origins.
/// </summary>
public partial class CookieAuthMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<CookieAuthMiddleware> _logger;
    private readonly CookieAuthOptions _options;
    private readonly string _cookieName;
    private readonly string _oidcSessionCookieName;
    private readonly SessionRelayAuthenticator? _relayAuthenticator;
    private readonly IOptions<CentralFederationOptions>? _federationOptions;

    /// <summary>
    /// Initializes a new instance of <see cref="CookieAuthMiddleware"/>.
    /// </summary>
    public CookieAuthMiddleware(
        RequestDelegate next,
        IWebHostEnvironment env,
        ILogger<CookieAuthMiddleware> logger,
        IOptions<CookieAuthOptions> options,
        IOptions<Core.Application.Settings.BrandingSettings> brandingOptions,
        SessionRelayAuthenticator? relayAuthenticator = null,
        IOptions<CentralFederationOptions>? federationOptions = null
    )
    {
        _next = next;
        _env = env;
        _logger = logger;
        _options = options.Value;
        _cookieName = brandingOptions.Value.RefreshTokenCookie;
        _oidcSessionCookieName = brandingOptions.Value.OidcSessionCookie;
        _relayAuthenticator = relayAuthenticator;
        _federationOptions = federationOptions;
    }

    /// <summary>
    /// Processes auth POST routes: verifies S2S relay HMAC headers when present, injects refresh
    /// cookies into token-consuming endpoints, clears session cookies on logout respecting
    /// <c>LogoutScope</c>, and strips <c>refreshToken</c> from JSON payloads.
    /// </summary>
    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value?.ToLowerInvariant() ?? "";
        var prefix = _options.AuthPathPrefix.ToLowerInvariant();
        var isOperationalUserChangePasswordRoute =
            context.Request.Method == "POST" && IsOperationalUserChangePasswordPath(path);

        if (
            context.Request.Method != "POST"
            || (!path.StartsWith(prefix, StringComparison.Ordinal) && !isOperationalUserChangePasswordRoute)
        )
        {
            await _next(context);
            return;
        }

        var relayOutcome = await ValidateRelayRequestAsync(context);
        if (relayOutcome.IsRelayRequest && !relayOutcome.IsAuthenticated)
        {
            await WriteRelayErrorAsync(context, relayOutcome);
            return;
        }

        var relayAuthenticated = relayOutcome.IsAuthenticated;
        if (relayAuthenticated)
        {
            context.Items[RelayAuthenticatedContextKey] = true;
        }

        var remainder = isOperationalUserChangePasswordRoute ? "/change-password" : path[prefix.Length..];
        var suffix = isOperationalUserChangePasswordRoute ? "/change-password" : GetRouteSuffix(path, prefix);

        var shouldInjectCookie = MatchesRoute(remainder, suffix, _options.CookieReadSuffixes);
        var shouldInterceptResponse = MatchesRoute(
            remainder,
            suffix,
            _options.TokenResponseSuffixes
        );
        var shouldClearCookie = MatchesRoute(remainder, suffix, _options.CookieClearSuffixes);

        var preResolvedClearOidc =
            shouldClearCookie && await ResolveClearOidcOnLogoutAsync(context);

        if (!relayAuthenticated && shouldInjectCookie)
        {
            if (!await TryInjectOrValidateRefreshCookieAsync(context))
            {
                return;
            }
        }

        if (!relayAuthenticated && shouldClearCookie && HasIncomingSessionCookie(context))
        {
            context.Items[CookieConsumedContextKey] = true;
        }

        if (shouldClearCookie && !shouldInterceptResponse)
        {
            var logoutOriginalBody = context.Response.Body;
            using var logoutBuffer = new MemoryStream();
            context.Response.Body = logoutBuffer;
            try
            {
                await _next(context);
                if (context.Response.StatusCode is >= 200 and < 400)
                {
                    var clearOidc =
                        context.Items.TryGetValue(
                            API.Security.AuthLogoutScopeHelper.ClearOidcSessionItemKey,
                            out var decided
                        ) && decided is bool decidedBool
                            ? decidedBool
                            : preResolvedClearOidc;
                    ClearRefreshTokenCookie(context, clearOidc);
                }

                logoutBuffer.Position = 0;
                await logoutBuffer.CopyToAsync(logoutOriginalBody);
            }
            finally
            {
                context.Response.Body = logoutOriginalBody;
            }
            return;
        }

        if (!shouldInterceptResponse)
        {
            await _next(context);
            return;
        }

        var originalBodyStream = context.Response.Body;
        using var memoryStream = new MemoryStream();
        context.Response.Body = memoryStream;

        try
        {
            await _next(context);
            memoryStream.Position = 0;

            var clearOidcAfter = shouldClearCookie && await ResolveClearOidcOnLogoutAsync(context);
            if (context.Response.StatusCode is >= 200 and < 300)
            {
                try
                {
                    if (
                        await TryProcessTokenResponseAsync(
                            context,
                            memoryStream,
                            originalBodyStream,
                            path,
                            suffix,
                            shouldClearCookie,
                            relayAuthenticated,
                            clearOidcAfter
                        )
                    )
                    {
                        return;
                    }
                }
                catch (JsonException ex)
                {
                    _logger.LogWarning(
                        ex,
                        "CookieAuth: Failed to parse auth response for cookie extraction"
                    );
                }
            }

            var evictDirectRefreshCookie =
                !relayAuthenticated
                && string.Equals(suffix, "/refresh", StringComparison.OrdinalIgnoreCase)
                && (
                    context.Response.StatusCode == StatusCodes.Status401Unauthorized
                    || (
                        context.Response.StatusCode == StatusCodes.Status403Forbidden
                        && await ResponseContainsErrorCodeAsync(
                            memoryStream,
                            "CROSS_PORTAL_PRINCIPAL_MISMATCH"
                        )
                    )
                );

            if (
                (shouldClearCookie && context.Response.StatusCode is >= 200 and < 400)
                || evictDirectRefreshCookie
            )
            {
                ClearRefreshTokenCookie(context, clearOidcAfter || evictDirectRefreshCookie);
            }

            memoryStream.Position = 0;
            await memoryStream.CopyToAsync(originalBodyStream);
        }
        finally
        {
            context.Response.Body = originalBodyStream;
        }
    }

    private static string GetRouteSuffix(string path, string prefix)
    {
        var remainder = path[prefix.Length..];
        if (string.IsNullOrEmpty(remainder))
            return "";

        var secondSlash = remainder.IndexOf('/', 1);
        return secondSlash >= 0 ? remainder[secondSlash..] : remainder;
    }

    private static bool MatchesRoute(string remainder, string suffix, string[] patterns) =>
        MatchesSuffix(suffix, patterns) || MatchesSuffix(remainder, patterns);

    private static bool MatchesSuffix(string suffix, string[] patterns)
    {
        foreach (var pattern in patterns)
        {
            if (suffix.StartsWith(pattern, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private void SetRefreshTokenCookie(
        HttpContext context,
        string refreshToken,
        bool staySignedIn,
        bool clearSudoCookie = true,
        bool clearOidcSession = true
    )
    {
        AuthCookiePolicy.AppendRefreshTokenCookie(
            context.Response,
            context,
            _env.IsDevelopment(),
            _cookieName,
            refreshToken,
            staySignedIn,
            _options.CookieMaxAge
        );

        if (clearOidcSession)
        {
            DeleteOidcSessionCookie(context);
        }

        if (clearSudoCookie)
        {
            context.Response.ClearSudoCookie(context);
        }
    }

    private static bool IsOperationalUserChangePasswordPath(string path) =>
        UserChangePasswordPathRegex().IsMatch(path);

    [GeneratedRegex(
        @"^/api/(?:v\d+/)?users/[^/]+/change-password$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex UserChangePasswordPathRegex();

    private static async Task<bool> ResponseContainsErrorCodeAsync(
        MemoryStream stream,
        string errorCode
    )
    {
        stream.Position = 0;
        using var reader = new StreamReader(stream, leaveOpen: true);
        var body = await reader.ReadToEndAsync();
        stream.Position = 0;
        return body.Contains(errorCode, StringComparison.Ordinal);
    }

    private void ClearRefreshTokenCookie(HttpContext context, bool clearOidcSession)
    {
        AuthCookiePolicy.ClearSessionCookies(
            context.Response,
            context,
            _env.IsDevelopment(),
            _cookieName,
            _oidcSessionCookieName,
            clearOidcSession: clearOidcSession
        );
    }

    private void DeleteOidcSessionCookie(HttpContext context)
    {
        if (context.Response.HasStarted || string.IsNullOrWhiteSpace(_oidcSessionCookieName))
            return;

        context.Response.Cookies.Delete(
            _oidcSessionCookieName,
            AuthCookiePolicy.CreateHttpOnlyCookieOptions(
                context,
                _env.IsDevelopment(),
                path: "/",
                preserveHttpsSecureInDev: true
            )
        );
    }
}
