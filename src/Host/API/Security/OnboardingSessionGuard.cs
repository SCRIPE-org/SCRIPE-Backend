using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace API.Security;

/// <summary>
/// Issues and verifies HMAC-SHA256-signed HttpOnly session cookies for anonymous public
/// onboarding sessions so <c>POST /api/v1/onboarding/answer</c> requests are scoped to a
/// server-issued session and cannot overwrite arbitrary <c>SessionRef</c> identifiers.
/// </summary>
internal static class OnboardingSessionGuard
{
    public const string SessionCookieName = "scr_onboarding_sid";
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(2);
    private static readonly byte[] ProcessEphemeralKey = RandomNumberGenerator.GetBytes(32);

    public static string EnsureSignedSessionCookie(
        HttpContext? httpContext,
        IConfiguration? configuration
    )
    {
        if (httpContext is null)
            return string.Empty;

        if (TryValidateSignedSessionCookie(httpContext, configuration, out var existingSid))
            return existingSid;

        var sessionId = Guid.NewGuid().ToString("N");
        var expiresAtUnix = DateTimeOffset.UtcNow.Add(SessionLifetime).ToUnixTimeSeconds();
        var signatureHex = ComputeSignatureHex(sessionId, expiresAtUnix, configuration);
        var cookieValue = $"{sessionId}.{expiresAtUnix}.{signatureHex}";

        httpContext.Response.Cookies.Append(
            SessionCookieName,
            cookieValue,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = httpContext.Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                Path = "/",
                IsEssential = true,
                Expires = DateTimeOffset.UtcNow.Add(SessionLifetime),
            }
        );

        return sessionId;
    }

    public static bool TryValidateSignedSessionCookie(
        HttpContext? httpContext,
        IConfiguration? configuration,
        out string sessionId
    )
    {
        sessionId = string.Empty;
        if (
            httpContext is null
            || !httpContext.Request.Cookies.TryGetValue(SessionCookieName, out var rawCookie)
            || string.IsNullOrWhiteSpace(rawCookie)
        )
        {
            return false;
        }

        var parts = rawCookie.Split('.');
        if (parts.Length != 3)
            return false;

        var candidateSid = parts[0];
        if (!Guid.TryParseExact(candidateSid, "N", out var parsedSid) || parsedSid == Guid.Empty)
            return false;

        if (
            !long.TryParse(parts[1], out var expiresAtUnix)
            || DateTimeOffset.FromUnixTimeSeconds(expiresAtUnix) <= DateTimeOffset.UtcNow
        )
        {
            return false;
        }

        byte[] providedSig;
        try
        {
            providedSig = Convert.FromHexString(parts[2]);
        }
        catch (FormatException)
        {
            return false;
        }

        var expectedSig = ComputeSignatureBytes(candidateSid, expiresAtUnix, configuration);
        if (
            providedSig.Length != expectedSig.Length
            || !CryptographicOperations.FixedTimeEquals(providedSig, expectedSig)
        )
        {
            return false;
        }

        sessionId = candidateSid;
        return true;
    }

    private static string ComputeSignatureHex(
        string sessionId,
        long expiresAtUnix,
        IConfiguration? configuration
    ) => Convert.ToHexString(ComputeSignatureBytes(sessionId, expiresAtUnix, configuration));

    private static byte[] ComputeSignatureBytes(
        string sessionId,
        long expiresAtUnix,
        IConfiguration? configuration
    )
    {
        var configuredSecret = configuration?["Jwt:Secret"];
        var keyMaterial =
            !string.IsNullOrWhiteSpace(configuredSecret) && configuredSecret.Length >= 32
                ? Encoding.UTF8.GetBytes($"onboarding:{configuredSecret}")
                : ProcessEphemeralKey;

        var payload = Encoding.UTF8.GetBytes($"{sessionId}:{expiresAtUnix}");
        return HMACSHA256.HashData(keyMaterial, payload);
    }
}
