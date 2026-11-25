using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Text;

namespace API.Middleware;

/// <summary>
/// Signed double-submit CSRF token issuance, HMAC validation, and rejection helpers for
/// <see cref="CsrfMiddleware"/>.
/// </summary>
public sealed partial class CsrfMiddleware
{
    private void IssueSignedCsrfToken(HttpContext context)
    {
        if (context.Response.HasStarted)
            return;

        var sessionJti =
            context.User.FindFirst(JwtRegisteredClaimNames.Jti)?.Value
            ?? context.User.FindFirst("jti")?.Value
            ?? string.Empty;

        var (token, _) = GenerateHmacToken(sessionJti);

        context.Response.Cookies.Append(
            _options.CookieName,
            token,
            new CookieOptions
            {
                HttpOnly = false, // Frontend JS must be able to read it (same-origin)
                Secure = true, // __Host- REQUIRES Secure=true
                SameSite = SameSiteMode.None, // Required for cross-origin with credentials
                Path = "/", // __Host- REQUIRES Path=/
                MaxAge = _options.CookieMaxAge,
            }
        );

        context.Response.Headers["X-CSRF-Token"] = token;

        var existingExpose = context.Response.Headers.AccessControlExposeHeaders.ToString();
        if (!existingExpose.Contains("X-CSRF-Token", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.Headers.AccessControlExposeHeaders = string.IsNullOrEmpty(
                existingExpose
            )
                ? "X-CSRF-Token"
                : $"{existingExpose}, X-CSRF-Token";
        }
    }

    private (string token, string nonce) GenerateHmacToken(string sessionJti)
    {
        var nonceBytes = RandomNumberGenerator.GetBytes(32);
        var nonceHex = Convert.ToHexString(nonceBytes).ToLowerInvariant();

        var message = $"{sessionJti.Length}!{sessionJti}!{nonceHex.Length}!{nonceHex}";
        var messageBytes = Encoding.UTF8.GetBytes(message);

        using var hmac = new HMACSHA256(_hmacKeyBytes);
        var hmacBytes = hmac.ComputeHash(messageBytes);
        var hmacHex = Convert.ToHexString(hmacBytes).ToLowerInvariant();

        return ($"{hmacHex}.{nonceHex}", nonceHex);
    }

    private bool ValidateHmacToken(string token, string sessionJti)
    {
        try
        {
            var dotIndex = token.IndexOf('.');
            if (dotIndex < 1 || dotIndex >= token.Length - 1)
                return false;

            var hmacPartFromRequest = token[..dotIndex];
            var nonceFromRequest = token[(dotIndex + 1)..];

            if (hmacPartFromRequest.Length != 64 || nonceFromRequest.Length != 64)
                return false;

            var message =
                $"{sessionJti.Length}!{sessionJti}!{nonceFromRequest.Length}!{nonceFromRequest}";
            var messageBytes = Encoding.UTF8.GetBytes(message);

            using var hmac = new HMACSHA256(_hmacKeyBytes);
            var expectedHmacBytes = hmac.ComputeHash(messageBytes);
            var expectedHmacHex = Convert.ToHexString(expectedHmacBytes).ToLowerInvariant();

            return CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(hmacPartFromRequest),
                Encoding.ASCII.GetBytes(expectedHmacHex)
            );
        }
        catch
        {
            return false;
        }
    }

    private static async Task WriteForbiddenAsync(
        HttpContext context,
        string errorCode,
        string message
    )
    {
        if (context.Response.HasStarted)
            return;
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(
            $$$"""{"statusCode":403,"errorCode":"{{{errorCode}}}","message":"{{{message}}}"}"""
        );
    }
}
