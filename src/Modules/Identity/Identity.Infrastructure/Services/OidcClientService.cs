// FILE-EXCEPTION: file length
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Core.Application.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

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
            catch (Exception ex) when (ex is System.Security.Cryptography.CryptographicException or FormatException)
            {
                throw new InvalidOperationException(
                    "Identity provider client secret could not be decrypted (stale or corrupted configuration)");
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

        // Decode ID token claims (without validation — the provider already validated)
        var claims = DecodeIdTokenClaims(idToken!);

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

    private static Dictionary<string, string> DecodeIdTokenClaims(string idToken)
    {
        // JWT structure: header.payload.signature — we just need the payload
        var parts = idToken.Split('.');
        if (parts.Length < 2)
            throw new InvalidOperationException("Invalid ID token format");

        var payload = parts[1];

        // Add padding if necessary
        switch (payload.Length % 4)
        {
            case 2:
                payload += "==";
                break;
            case 3:
                payload += "=";
                break;
        }

        var json = Encoding.UTF8.GetString(
            Convert.FromBase64String(payload.Replace('-', '+').Replace('_', '/'))
        );

        var doc = JsonDocument.Parse(json);
        var claims = new Dictionary<string, string>();

        foreach (var prop in doc.RootElement.EnumerateObject())
        {
            claims[prop.Name] = prop.Value.ToString();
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
