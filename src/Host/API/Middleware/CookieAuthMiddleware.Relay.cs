using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using API.Security;
using Core.Application.Authorization;
using Core.Infrastructure.Security;
using Identity.Application.Abstractions;
using Identity.Application.Options;
using Microsoft.Extensions.Options;

namespace API.Middleware;

/// <summary>
/// Session relay validation, JSON refresh-token stripping, and split <c>LogoutScope</c>
/// cookie/header emission helpers for <see cref="CookieAuthMiddleware"/> (<c>SEC-RELAY-01</c>,
/// <c>GAP-05</c>).
/// </summary>
public partial class CookieAuthMiddleware
{
    /// <summary><see cref="HttpContext.Items"/> key indicating a browser session cookie was consumed on this request.</summary>
    public const string CookieConsumedContextKey = "Scripe.CookieAuth.CookieConsumed";

    /// <summary><see cref="HttpContext.Items"/> key indicating this request passed signed S2S relay verification.</summary>
    public const string RelayAuthenticatedContextKey = "Scripe.CookieAuth.RelayAuthenticated";

    private bool HasIncomingSessionCookie(HttpContext context) =>
        !string.IsNullOrEmpty(context.Request.Cookies[_cookieName])
        || !string.IsNullOrEmpty(context.Request.Cookies["scr_refresh_token"])
        || (
            !string.IsNullOrEmpty(_oidcSessionCookieName)
            && !string.IsNullOrEmpty(context.Request.Cookies[_oidcSessionCookieName])
        );

    private async Task<SessionRelayValidationOutcome> ValidateRelayRequestAsync(HttpContext context)
    {
        if (!SessionRelayAuthenticator.HasAnyRelayHeader(context.Request))
            return SessionRelayValidationOutcome.NotRelay();

        var authenticator =
            _relayAuthenticator ?? context.RequestServices?.GetService<SessionRelayAuthenticator>();
        if (authenticator is null)
        {
            var fedOpts =
                _federationOptions
                ?? context.RequestServices?.GetService<IOptions<CentralFederationOptions>>();
            if (
                fedOpts is null
                || !fedOpts.Value.Enabled
                || !fedOpts.Value.EnableCustomDomainFirstPartySessionRelay
            )
            {
                return SessionRelayValidationOutcome.Fail(
                    StatusCodes.Status401Unauthorized,
                    "SESSION_RELAY_DISABLED",
                    "Session relay authentication is not enabled."
                );
            }

            return SessionRelayValidationOutcome.Fail(
                StatusCodes.Status503ServiceUnavailable,
                "SESSION_RELAY_UNAVAILABLE",
                "Session relay authenticator is not configured."
            );
        }

        return await authenticator.AuthenticateAsync(context, context.RequestAborted);
    }

    private static async Task WriteRelayErrorAsync(
        HttpContext context,
        SessionRelayValidationOutcome outcome
    )
    {
        if (context.Response.HasStarted)
            return;

        context.Response.StatusCode = outcome.FailureStatusCode;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(
            $$$"""{"statusCode":{{{outcome.FailureStatusCode}}},"errorCode":"{{{outcome.ErrorCode}}}","message":"{{{outcome.ErrorMessage}}}"}""",
            Encoding.UTF8
        );
    }

    private async Task<bool> ResolveClearOidcOnLogoutAsync(HttpContext context)
    {
        if (
            context.Items.TryGetValue(AuthLogoutScopeHelper.ClearOidcSessionItemKey, out var cached)
            && cached is bool cachedDecision
        )
        {
            return cachedDecision;
        }

        string? logoutScope = null;
        if (context.Request.Body is not null)
        {
            try
            {
                context.Request.EnableBuffering();
                context.Request.Body.Position = 0;
                var bodyText = await new StreamReader(
                    context.Request.Body,
                    Encoding.UTF8,
                    leaveOpen: true
                ).ReadToEndAsync();
                context.Request.Body.Position = 0;

                if (!string.IsNullOrWhiteSpace(bodyText))
                {
                    using var doc = JsonDocument.Parse(bodyText);
                    if (
                        doc.RootElement.ValueKind == JsonValueKind.Object
                        && (
                            doc.RootElement.TryGetProperty("logoutScope", out var scopeProp)
                            || doc.RootElement.TryGetProperty("LogoutScope", out scopeProp)
                        )
                        && scopeProp.ValueKind == JsonValueKind.String
                    )
                    {
                        logoutScope = scopeProp.GetString();
                    }
                }
            }
            catch (JsonException)
            {
                context.Request.Body.Position = 0;
            }
        }

        var fedOptions =
            _federationOptions
            ?? context.RequestServices?.GetService<IOptions<CentralFederationOptions>>();
        return AuthLogoutScopeHelper.ShouldClearOidcSession(logoutScope, fedOptions);
    }

    private static string? ResolveRelayPrincipal(HttpContext context, JsonElement response)
    {
        if (
            (
                !response.TryGetProperty("accessToken", out var token)
                && !response.TryGetProperty("AccessToken", out token)
            )
            || token.ValueKind != JsonValueKind.String
            || token.GetString() is not { Length: > 0 } accessToken
        )
            return null;

        var family = context
            .RequestServices.GetRequiredService<IJwtService>()
            .GetRelayResponsePrincipalType(accessToken);
        if (family is not (AccountPrincipalTypes.User or AccountPrincipalTypes.CustomerAccount))
            return null;

        foreach (var property in response.EnumerateObject())
        {
            if (
                property.Name
                    is "type"
                        or "Type"
                        or "principalType"
                        or "PrincipalType"
                        or AccountPrincipalTypes.ClaimName
                && (
                    property.Value.ValueKind != JsonValueKind.String
                    || property.Value.GetString() != family
                )
            )
                return null;
        }
        return family;
    }

    private async Task<bool> TryProcessTokenResponseAsync(
        HttpContext context,
        MemoryStream memoryStream,
        Stream originalBodyStream,
        string path,
        string suffix,
        bool shouldClearCookie,
        bool relayAuthenticated,
        bool clearOidcOnLogout
    )
    {
        var responseBody = await new StreamReader(memoryStream).ReadToEndAsync();
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            memoryStream.Position = 0;
            await memoryStream.CopyToAsync(originalBodyStream);
            return true;
        }

        using var doc = JsonDocument.Parse(responseBody);
        var root = doc.RootElement;
        if (
            root.ValueKind != JsonValueKind.Object
            || (
                !root.TryGetProperty("refreshToken", out var refreshTokenElement)
                && !root.TryGetProperty("RefreshToken", out refreshTokenElement)
            )
            || refreshTokenElement.ValueKind != JsonValueKind.String
        )
        {
            return false;
        }

        var refreshToken = refreshTokenElement.GetString();
        if (string.IsNullOrEmpty(refreshToken))
            return false;

        var staySignedIn = false;
        if (
            root.TryGetProperty("staySignedIn", out var staySignedInElement)
            || root.TryGetProperty("StaySignedIn", out staySignedInElement)
        )
        {
            staySignedIn = staySignedInElement.ValueKind == JsonValueKind.True;
        }

        if (relayAuthenticated)
        {
            var family = ResolveRelayPrincipal(context, root);
            if (family is null)
            {
                // Consume the buffered response so the caller cannot forward its original tokens.
                // Never invite a retry with an already rotated credential.
                var errorCode = suffix.TrimEnd('/') switch
                {
                    "/refresh" => "SESSION_ROTATED_SIGN_IN_REQUIRED",
                    "/change-password" or "/force-change-password" =>
                        "PASSWORD_CHANGED_SIGN_IN_REQUIRED",
                    _ => "INVALID_RELAY_PRINCIPAL",
                };
                var error = JsonSerializer.SerializeToUtf8Bytes(new { errorCode });
                context.Response.StatusCode =
                    errorCode == "INVALID_RELAY_PRINCIPAL"
                        ? StatusCodes.Status502BadGateway
                        : StatusCodes.Status401Unauthorized;
                context.Response.Headers.CacheControl = "no-store";
                context.Response.ContentLength = error.Length;
                await originalBodyStream.WriteAsync(error, context.RequestAborted);
                return true;
            }
            context.Response.Headers[SessionRelayAuthenticator.ResponsePrincipalTypeHeader] =
                family;
            var maxAgeSeconds = staySignedIn
                ? Math.Max(1L, (long)_options.CookieMaxAge.TotalSeconds)
                : 0L;
            context.Response.Headers[SessionRelayAuthenticator.ResponseRefreshTokenHeader] =
                refreshToken;
            context.Response.Headers[SessionRelayAuthenticator.ResponseRefreshMaxAgeHeader] =
                maxAgeSeconds.ToString(CultureInfo.InvariantCulture);
        }
        else
        {
            var isSilentRefresh = string.Equals(
                suffix,
                "/refresh",
                StringComparison.OrdinalIgnoreCase
            );
            var preserveOidcSession =
                isSilentRefresh
                || path.EndsWith("/sso/handoff", StringComparison.OrdinalIgnoreCase)
                || string.Equals(
                    suffix,
                    "/complete-workspace-selection",
                    StringComparison.OrdinalIgnoreCase
                )
                || (
                    string.Equals(suffix, "/2fa/verify", StringComparison.OrdinalIgnoreCase)
                    && context.Items.TryGetValue(
                        AuthLogoutScopeHelper.PreserveOidcSessionItemKey,
                        out var preserve
                    )
                    && preserve is true
                )
                || string.Equals(suffix, "/change-password", StringComparison.OrdinalIgnoreCase)
                || string.Equals(
                    suffix,
                    "/force-change-password",
                    StringComparison.OrdinalIgnoreCase
                );
            SetRefreshTokenCookie(
                context,
                refreshToken,
                staySignedIn,
                clearSudoCookie: !isSilentRefresh,
                clearOidcSession: !preserveOidcSession
            );
        }

        var node = JsonNode.Parse(responseBody)!.AsObject();
        node.Remove("refreshToken");
        node.Remove("RefreshToken");
        node.Remove("staySignedIn");
        node.Remove("StaySignedIn");
        var modifiedBytes = JsonSerializer.SerializeToUtf8Bytes(node);

        context.Response.ContentLength = modifiedBytes.Length;
        await originalBodyStream.WriteAsync(modifiedBytes);

        if (shouldClearCookie && context.Response.StatusCode is >= 200 and < 400)
        {
            ClearRefreshTokenCookie(context, clearOidcOnLogout);
        }

        _logger.LogDebug(
            "CookieAuth: Refresh token moved to {DeliveryTarget} for {Path}",
            relayAuthenticated ? "session relay headers" : "httpOnly cookie",
            path
        );
        return true;
    }
}
