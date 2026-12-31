namespace Core.Application.Authorization;

/// <summary>
/// Marker service registered by Identity when OpenIddict token validation is configured on the host.
/// </summary>
public interface IOidcValidationSchemeMarker;

/// <summary>
/// Default marker implementation registered alongside OpenIddict validation.
/// </summary>
public sealed class OidcValidationSchemeMarker : IOidcValidationSchemeMarker;

/// <summary>
/// Shared constants for OpenIddict per-user authorization ownership, revocation stamps,
/// and downstream <c>BearerOrPat</c> validation routing.
/// </summary>
public static class OidcGrantConstants
{
    /// <summary>Authentication scheme name matching <c>OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme</c>.</summary>
    public const string ValidationScheme = "OpenIddict.Validation.AspNetCore";

    /// <summary>OpenIddict authorization <c>Properties</c> key storing the bound tenant ID (<c>"D"</c> format or empty string for tenantless platform users).</summary>
    public const string AuthorizationTenantProperty = "tenantId";

    /// <summary>OpenIddict authorization <c>Properties</c> key storing the canonical principal family (<c>user</c> or <c>customer_account</c>).</summary>
    public const string AuthorizationPrincipalTypeProperty = "principalType";

    /// <summary>Cache key prefix storing fast-reject revocation stamps for withdrawn OpenIddict authorizations.</summary>
    public const string RevokedAuthorizationCachePrefix = "oidc:auth-revoked:";

    /// <summary>Minimum TTL retained for authorization revocation stamps to outlive issued access/refresh tokens.</summary>
    public static readonly TimeSpan MinimumRevocationStampLifetime = TimeSpan.FromDays(30);

    /// <summary>Builds the distributed cache key for a withdrawn OpenIddict authorization identifier.</summary>
    public static string RevokedAuthorizationCacheKey(string authorizationId) =>
        $"{RevokedAuthorizationCachePrefix}{authorizationId.Trim()}";

    /// <summary>
    /// Returns true when a raw bearer token (without the <c>Bearer </c> prefix) should be routed
    /// to OpenIddict validation rather than symmetric HMAC <c>JwtBearer</c> or PAT authentication.
    /// OpenIddict issues either 5-segment encrypted JWE tokens (4 dots) or opaque reference tokens (0 dots),
    /// whereas first-party HMAC JWTs always contain exactly 3 dot-separated segments (2 dots).
    /// </summary>
    public static bool IsPotentialOpenIddictBearerToken(string? rawToken)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
            return false;

        var trimmed = rawToken.Trim();
        if (trimmed.StartsWith("scr_pat_", StringComparison.Ordinal))
            return false;

        var dots = 0;
        foreach (var ch in trimmed)
        {
            if (ch == '.')
            {
                dots++;
                if (dots > 4)
                    return true;
            }
        }

        return dots != 2;
    }
}
