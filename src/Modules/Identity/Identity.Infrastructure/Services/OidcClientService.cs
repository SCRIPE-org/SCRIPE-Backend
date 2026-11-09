// FILE-EXCEPTION: file length
using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Core.Application.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Implements OIDC Client operations — initiating SSO login and handling callbacks
/// by communicating directly with external identity providers.
/// </summary>
public sealed class OidcClientService : IOidcClientService
{
    private readonly IIdentityProviderRepository _idpRepository;
    private readonly HttpClient _httpClient;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILogger<OidcClientService> _logger;

    public OidcClientService(
        IIdentityProviderRepository idpRepository,
        HttpClient httpClient,
        IIdEncryptionService idEncryption,
        ILogger<OidcClientService> logger
    )
    {
        _idpRepository = idpRepository;
        _httpClient = httpClient;
        _idEncryption = idEncryption;
        _logger = logger;
    }

    public async Task<OidcChallengeResult> CreateChallengeAsync(
        Guid identityProviderId,
        string callbackUrl,
        CancellationToken ct = default
    )
    {
        var idp =
            await _idpRepository.GetByIdAsync(identityProviderId, ct)
            ?? throw new InvalidOperationException(
                $"Identity provider {identityProviderId} not found"
            );

        if (string.IsNullOrEmpty(idp.Authority))
            throw new InvalidOperationException(
                "Identity provider Authority URL is not configured"
            );

        if (string.IsNullOrEmpty(idp.ClientId))
            throw new InvalidOperationException("Identity provider ClientId is not configured");

        // Discover OIDC configuration
        var oidcConfig = await DiscoverOidcConfigurationAsync(idp.Authority, ct);

        // Generate PKCE code verifier and challenge
        var codeVerifier = GenerateCodeVerifier();
        var codeChallenge = GenerateCodeChallenge(codeVerifier);

        // Generate state for CSRF protection
        var state = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

        // Build authorization URL
        var scopes = idp.Scopes ?? "openid profile email";
        var redirectUri = idp.RedirectUri ?? callbackUrl;

        var queryParameters = new Dictionary<string, string?>
        {
            ["client_id"] = idp.ClientId,
            ["response_type"] = "code",
            ["scope"] = scopes,
            ["redirect_uri"] = redirectUri,
            ["state"] = state,
            ["code_challenge"] = codeChallenge,
            ["code_challenge_method"] = "S256",
        };

        var authUrl = Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(
            oidcConfig.AuthorizationEndpoint,
            queryParameters
        );

        _logger.LogInformation(
            "Created OIDC challenge for provider {ProviderId} ({ProviderName})",
            identityProviderId,
            idp.Name
        );

        return new OidcChallengeResult
        {
            AuthorizationUrl = authUrl,
            CodeVerifier = codeVerifier,
            State = state,
        };
    }

    public async Task<OidcUserInfo> HandleCallbackAsync(
        Guid identityProviderId,
        string authorizationCode,
        string codeVerifier,
        string callbackUrl,
        CancellationToken ct = default
    )
    {
        var idp =
            await _idpRepository.GetByIdAsync(identityProviderId, ct)
            ?? throw new InvalidOperationException(
                $"Identity provider {identityProviderId} not found"
            );

        if (string.IsNullOrEmpty(idp.Authority))
            throw new InvalidOperationException(
                "Identity provider Authority URL is not configured"
            );

        if (string.IsNullOrEmpty(idp.ClientId))
            throw new InvalidOperationException("Identity provider ClientId is not configured");

        // Discover OIDC configuration
        var oidcConfig = await DiscoverOidcConfigurationAsync(idp.Authority, ct);

        // Exchange authorization code for tokens
        var tokenRequest = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = authorizationCode,
            ["redirect_uri"] = idp.RedirectUri ?? callbackUrl,
            ["client_id"] = idp.ClientId,
            ["code_verifier"] = codeVerifier,
        };

        // Add client secret if configured (confidential client). DecryptString throws on a
        // stale/corrupted persisted value when the legacy-plaintext fallback is disabled --
        // converted to the same InvalidOperationException the caller already handles for
        // other provider-misconfiguration cases, rather than letting it become an
        // uncontrolled 500 during an OAuth callback.
        if (!string.IsNullOrEmpty(idp.ClientSecretEncrypted))
        {
            string decryptedSecret;
            try
            {
                decryptedSecret = _idEncryption.DecryptString(idp.ClientSecretEncrypted);
            }
            catch (Exception ex)
                when (ex is System.Security.Cryptography.CryptographicException or FormatException)
            {
                throw new InvalidOperationException(
                    "Identity provider client secret could not be decrypted (stale or corrupted configuration)"
                );
            }
            tokenRequest["client_secret"] = decryptedSecret;
        }

        var tokenResponse = await _httpClient.PostAsync(
            oidcConfig.TokenEndpoint,
            new FormUrlEncodedContent(tokenRequest),
            ct
        );

        if (!tokenResponse.IsSuccessStatusCode)
        {
            var error = await tokenResponse.Content.ReadAsStringAsync(ct);
            _logger.LogError(
                "OIDC token exchange failed for provider {ProviderId}: {Error}",
                identityProviderId,
                error
            );
            throw new InvalidOperationException($"Token exchange failed: {error}");
        }

        var tokenResult = await tokenResponse.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Extract user info from the ID token or call the userinfo endpoint
        var idToken = tokenResult.GetProperty("id_token").GetString();
        var accessToken = tokenResult.GetProperty("access_token").GetString();

        if (string.IsNullOrEmpty(idToken))
        {
            throw new InvalidOperationException(
                "Token endpoint response did not include an id_token"
            );
        }

        // Validate the ID token's signature, issuer, and audience against the provider's own
        // JWKS before trusting any claim inside it. For a tenant-registered custom provider,
        // idp.Authority/ClientId/ClientSecret are all client-supplied at creation time — the
        // registering tenant effectively controls "the provider," so trusting an unverified
        // token let any claim (including an arbitrary email) through unchecked. See
        // SCRIPE_System_Recovery_Master_Ledger.md SF-1.
        var claims = await ValidateAndDecodeIdTokenClaimsAsync(idToken, idp, oidcConfig, ct);

        // Apply claim mapping if configured
        var claimMapping = ParseClaimMapping(idp.ClaimMappingJson);

        var subject =
            GetClaimValue(claims, claimMapping, "sub")
            ?? throw new InvalidOperationException("ID token missing 'sub' claim");
        var email = GetClaimValue(claims, claimMapping, "email");
        var name =
            GetClaimValue(claims, claimMapping, "name")
            ?? GetClaimValue(claims, claimMapping, "preferred_username");

        _logger.LogInformation(
            "OIDC callback successful for provider {ProviderId}, subject: {Subject}",
            identityProviderId,
            subject
        );

        return new OidcUserInfo
        {
            Subject = subject,
            Email = email,
            Name = name,
            ProviderName = idp.Slug,
            IdentityProviderId = identityProviderId,
            TenantId = idp.TenantId,
        };
    }

    // ─── Private helpers ────────────────────────────────────────

    private async Task<OidcDiscoveryDocument> DiscoverOidcConfigurationAsync(
        string authority,
        CancellationToken ct
    )
    {
        var wellKnownUrl = authority.TrimEnd('/') + "/.well-known/openid-configuration";
        var response =
            await _httpClient.GetFromJsonAsync<OidcDiscoveryDocument>(wellKnownUrl, ct)
            ?? throw new InvalidOperationException("Failed to discover OIDC configuration");
        return response;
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

    /// <summary>
    /// Validates the ID token's signature (via the provider's own JWKS), issuer, audience,
    /// and lifetime, then returns its claims. Replaces a prior implementation that
    /// base64-decoded the payload with zero cryptographic verification — for a
    /// tenant-registered custom provider, the registering tenant controls the token
    /// endpoint's response entirely, so an unverified token could assert any claim
    /// (including an arbitrary email), which combined with unscoped account lookup
    /// enabled cross-tenant impersonation (SF-1).
    /// </summary>
    private async Task<Dictionary<string, string>> ValidateAndDecodeIdTokenClaimsAsync(
        string idToken,
        Identity.Domain.Entities.IdentityProvider idp,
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
        {
            claims[claim.Type] = claim.Value;
        }

        return claims;
    }

    private static Dictionary<string, string> ParseClaimMapping(string? claimMappingJson)
    {
        if (string.IsNullOrWhiteSpace(claimMappingJson))
            return new Dictionary<string, string>();

        return JsonSerializer.Deserialize<Dictionary<string, string>>(claimMappingJson)
            ?? new Dictionary<string, string>();
    }

    private static string? GetClaimValue(
        Dictionary<string, string> claims,
        Dictionary<string, string> mapping,
        string standardClaimName
    )
    {
        // First try the mapped name, then fall back to standard
        if (
            mapping.TryGetValue(standardClaimName, out var mappedName)
            && claims.TryGetValue(mappedName, out var mappedValue)
        )
        {
            return mappedValue;
        }

        return claims.GetValueOrDefault(standardClaimName);
    }

    // ─── DTOs ───────────────────────────────────────────────────

    private sealed class OidcDiscoveryDocument
    {
        [System.Text.Json.Serialization.JsonPropertyName("authorization_endpoint")]
        public string AuthorizationEndpoint { get; set; } = null!;

        [System.Text.Json.Serialization.JsonPropertyName("token_endpoint")]
        public string TokenEndpoint { get; set; } = null!;

        [System.Text.Json.Serialization.JsonPropertyName("userinfo_endpoint")]
        public string? UserinfoEndpoint { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("jwks_uri")]
        public string? JwksUri { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("issuer")]
        public string? Issuer { get; set; }
    }
}
