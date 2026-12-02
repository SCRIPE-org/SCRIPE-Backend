using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Identity.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Endpoint discovery, PKCE helpers, and OAuth2 authorization-code exchange for <see cref="OidcClientService"/>.
/// </summary>
public sealed partial class OidcClientService
{
    // Entra ID multi-tenant / template issuers: https://login.microsoftonline.com/{tenantid}/v2.0
    private static readonly Regex TenantIdPlaceholder = new(
        @"\{tenant-?id\}",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(100)
    );

    private sealed record ProviderEndpoints(
        string AuthorizationEndpoint,
        string TokenEndpoint,
        string? UserInfoEndpoint,
        string? JwksUri,
        string? Issuer
    );

    private sealed record TokenExchangeResult(string? IdToken, string? AccessToken);

    private async Task<ProviderEndpoints> ResolveEndpointsAsync(
        IdentityProvider idp,
        string protocol,
        CancellationToken ct
    )
    {
        if (protocol == ProtocolOAuth2)
        {
            // Pure OAuth2 has no discovery: every endpoint is explicit configuration.
            return new ProviderEndpoints(
                RequireSafeExternalUrl("AuthorizationEndpoint", idp.AuthorizationEndpoint),
                RequireSafeExternalUrl("TokenEndpoint", idp.TokenEndpoint),
                string.IsNullOrWhiteSpace(idp.UserInformationEndpoint)
                    ? null
                    : RequireSafeExternalUrl(
                        "UserInformationEndpoint",
                        idp.UserInformationEndpoint
                    ),
                null,
                null
            );
        }

        if (string.IsNullOrWhiteSpace(idp.Authority))
            throw new InvalidOperationException(
                "Identity provider Authority URL is not configured"
            );

        var discovery = await DiscoverOidcConfigurationAsync(idp.Authority, ct);
        var userInfoEndpoint = string.IsNullOrWhiteSpace(idp.UserInformationEndpoint)
            ? discovery.UserinfoEndpoint
            : idp.UserInformationEndpoint;

        return new ProviderEndpoints(
            RequireSafeExternalUrl(
                "AuthorizationEndpoint",
                string.IsNullOrWhiteSpace(idp.AuthorizationEndpoint)
                    ? discovery.AuthorizationEndpoint
                    : idp.AuthorizationEndpoint
            ),
            RequireSafeExternalUrl(
                "TokenEndpoint",
                string.IsNullOrWhiteSpace(idp.TokenEndpoint)
                    ? discovery.TokenEndpoint
                    : idp.TokenEndpoint
            ),
            string.IsNullOrWhiteSpace(userInfoEndpoint)
                ? null
                : RequireSafeExternalUrl("UserInfoEndpoint", userInfoEndpoint),
            string.IsNullOrWhiteSpace(discovery.JwksUri)
                ? null
                : RequireSafeExternalUrl("JwksUri", discovery.JwksUri),
            discovery.Issuer
        );
    }

    private async Task<OidcDiscoveryDocument> DiscoverOidcConfigurationAsync(
        string authority,
        CancellationToken ct
    )
    {
        // An Entra authority written with a {tenantid} placeholder is discovered through the tenant-agnostic
        // "common" endpoint; the per-token issuer is then validated against the token's own "tid".
        var discoveryAuthority = TenantIdPlaceholder.Replace(authority, "common");
        var wellKnownUrl = discoveryAuthority.TrimEnd('/') + "/.well-known/openid-configuration";
        RequireSafeExternalUrl("Authority", wellKnownUrl);
        return await _httpClient.GetFromJsonAsync<OidcDiscoveryDocument>(wellKnownUrl, ct)
            ?? throw new InvalidOperationException("Failed to discover OIDC configuration");
    }

    private string RequireSafeExternalUrl(string name, string? value)
    {
        var error = IdpConnectionProbe.ValidateExternalUrl(value, _allowPrivateNetworks);
        if (error is not null)
        {
            throw new InvalidOperationException($"Identity provider {name} rejected: {error}");
        }

        return value!;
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
    /// Returns the decrypted client secret, or <c>null</c> for public (PKCE-only) clients — an empty secret is never sent.
    /// </summary>
    private string? DecryptClientSecret(IdentityProvider idp)
    {
        if (string.IsNullOrEmpty(idp.ClientSecretEncrypted))
            return null;

        try
        {
            var secret = _idEncryption.DecryptString(idp.ClientSecretEncrypted);
            return string.IsNullOrWhiteSpace(secret) ? null : secret;
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            throw new InvalidOperationException(
                "Identity provider client secret could not be decrypted (stale or corrupted configuration)"
            );
        }
    }

    private async Task<TokenExchangeResult> ExchangeAuthorizationCodeAsync(
        IdentityProvider idp,
        ProviderEndpoints endpoints,
        string authorizationCode,
        string redirectUri,
        string codeVerifier,
        CancellationToken ct
    )
    {
        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = authorizationCode,
            ["redirect_uri"] = redirectUri,
            ["client_id"] = idp.ClientId!,
            ["code_verifier"] = codeVerifier,
        };

        var clientSecret = DecryptClientSecret(idp);
        if (clientSecret is not null)
            form["client_secret"] = clientSecret;

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoints.TokenEndpoint)
        {
            Content = new FormUrlEncodedContent(form),
        };
        // GitHub (and some other OAuth2 servers) answer with form-encoded text unless JSON is requested.
        request.Headers.Accept.ParseAdd("application/json");

        using var response = await _httpClient.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError(
                "Token exchange failed for provider {ProviderId}: HTTP {Status} {Error}",
                idp.Id,
                (int)response.StatusCode,
                body.Length > 500 ? body[..500] : body
            );
            throw new InvalidOperationException("Token exchange failed");
        }

        JsonElement root;
        try
        {
            root = JsonDocument.Parse(body).RootElement;
        }
        catch (JsonException)
        {
            throw new InvalidOperationException("Token endpoint returned a non-JSON response");
        }

        // Some providers (GitHub) signal errors with HTTP 200.
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("error", out var err))
        {
            _logger.LogError(
                "Token endpoint error for provider {ProviderId}: {Error}",
                idp.Id,
                err.ToString()
            );
            throw new InvalidOperationException("Token exchange failed");
        }

        return new TokenExchangeResult(
            TryGetString(root, "id_token"),
            TryGetString(root, "access_token")
        );
    }

    private static string? TryGetString(JsonElement root, string name) =>
        root.ValueKind == JsonValueKind.Object
        && root.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private sealed class OidcDiscoveryDocument
    {
        /// <summary>OIDC issuer identifier (may be a template for multi-tenant providers).</summary>
        [JsonPropertyName("issuer")]
        public string? Issuer { get; set; }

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
    }
}
