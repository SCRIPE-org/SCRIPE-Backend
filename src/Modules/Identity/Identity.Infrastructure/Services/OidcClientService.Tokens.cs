using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Identity.Domain.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace Identity.Infrastructure.Services;

/// <summary>
/// OIDC discovery caching, PKCE challenge generation, and ID token validation for <see cref="OidcClientService"/>.
/// </summary>
public sealed partial class OidcClientService
{
    private async Task<OidcDiscoveryDocument> DiscoverOidcConfigurationAsync(
        string authority,
        CancellationToken ct
    )
    {
        var wellKnownUrl = authority.TrimEnd('/') + "/.well-known/openid-configuration";
        return await _httpClient.GetFromJsonAsync<OidcDiscoveryDocument>(wellKnownUrl, ct)
            ?? throw new InvalidOperationException("Failed to discover OIDC configuration");
    }

    private static string GenerateCodeVerifier()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    private static string GenerateCodeChallenge(string codeVerifier)
    {
        var bytes = SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier));
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    private async Task<Dictionary<string, string>> ValidateAndDecodeIdTokenClaimsAsync(
        string idToken,
        IdentityProvider idp,
        OidcDiscoveryDocument oidcConfig,
        CancellationToken ct
    )
    {
        if (string.IsNullOrEmpty(oidcConfig.JwksUri))
        {
            throw new InvalidOperationException(
                "Identity provider discovery document did not include a jwks_uri; cannot verify ID token signature"
            );
        }

        var jwksJson = await _httpClient.GetStringAsync(oidcConfig.JwksUri, ct);
        var jwks = new JsonWebKeySet(jwksJson);

        var validationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = oidcConfig.Issuer,
            ValidateAudience = true,
            ValidAudience = idp.ClientId,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKeys = jwks.GetSigningKeys(),
            ClockSkew = TimeSpan.FromMinutes(2),
        };

        ClaimsPrincipal principal;
        try
        {
            var handler = new JwtSecurityTokenHandler();
            principal = handler.ValidateToken(idToken, validationParameters, out _);
        }
        catch (Exception ex) when (ex is SecurityTokenException or ArgumentException)
        {
            _logger.LogWarning(ex, "ID token validation failed for provider {ProviderId}", idp.Id);
            throw new InvalidOperationException(
                "ID token signature/issuer/audience validation failed",
                ex
            );
        }

        var claims = new Dictionary<string, string>();
        foreach (var claim in principal.Claims)
            claims[claim.Type] = claim.Value;

        return claims;
    }

    private static Dictionary<string, string> ParseClaimMapping(string? claimMappingJson) =>
        string.IsNullOrWhiteSpace(claimMappingJson)
            ? new Dictionary<string, string>()
            : JsonSerializer.Deserialize<Dictionary<string, string>>(claimMappingJson)
                ?? new Dictionary<string, string>();

    private static string? GetClaimValue(
        Dictionary<string, string> claims,
        Dictionary<string, string> mapping,
        string standardClaimName
    )
    {
        if (
            mapping.TryGetValue(standardClaimName, out var mappedName)
            && claims.TryGetValue(mappedName, out var mappedValue)
        )
        {
            return mappedValue;
        }

        return claims.GetValueOrDefault(standardClaimName);
    }

    private sealed class OidcDiscoveryDocument
    {
        /// <summary>OIDC authorization endpoint URI.</summary>
        [JsonPropertyName("authorization_endpoint")]
        public string AuthorizationEndpoint { get; set; } = null!;

        /// <summary>OIDC token endpoint URI.</summary>
        [JsonPropertyName("token_endpoint")]
        public string TokenEndpoint { get; set; } = null!;

        /// <summary>Optional OIDC userinfo endpoint URI.</summary>
        [JsonPropertyName("userinfo_endpoint")]
        public string? UserinfoEndpoint { get; set; }

        /// <summary>Optional JWKS endpoint URI.</summary>
        [JsonPropertyName("jwks_uri")]
        public string? JwksUri { get; set; }

        /// <summary>OIDC issuer identifier.</summary>
        [JsonPropertyName("issuer")]
        public string? Issuer { get; set; }
    }
}
