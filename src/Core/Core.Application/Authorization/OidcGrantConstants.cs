namespace Core.Application.Authorization;

/// <summary>
/// Shared constants for OpenIddict per-user authorization ownership, revocation stamps,
/// and dedicated OIDC validation endpoints.
/// </summary>
public static class OidcGrantConstants
{
    /// <summary>Authentication scheme name matching <c>OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme</c>.</summary>
    public const string ValidationScheme = "OpenIddict.Validation.AspNetCore";

    /// <summary>Defense-in-depth <c>auth_method</c> claim stamped on validated delegated OAuth/OIDC access tokens.</summary>
    public const string DelegatedAuthMethod = "oidc_delegated";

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
}
