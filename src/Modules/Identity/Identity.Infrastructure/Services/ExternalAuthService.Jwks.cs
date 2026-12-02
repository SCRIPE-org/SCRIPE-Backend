using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.IdentityModel.Tokens;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Shared OIDC discovery, JWKS retrieval, and claim extraction helpers for <see cref="ExternalAuthService"/>.
/// </summary>
public sealed partial class ExternalAuthService
{
    private async Task<(string? Issuer, string? JwksUri)?> FetchDiscoveryAsync(
        string discoveryUrl,
        CancellationToken ct
    )
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, discoveryUrl);
        using var response = await _httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        var json = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        if (json.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var jwksUri = TryGetJsonString(json, "jwks_uri");
        if (
            string.IsNullOrWhiteSpace(jwksUri)
            || !Uri.TryCreate(jwksUri, UriKind.Absolute, out var parsed)
            || parsed.Scheme != Uri.UriSchemeHttps
        )
        {
            return null;
        }

        return (TryGetJsonString(json, "issuer"), jwksUri);
    }

    private async Task<IList<SecurityKey>> FetchJwksKeysAsync(string jwksUri, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, jwksUri);
        using var response = await _httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            return [];
        }

        var jwksJson = await response.Content.ReadAsStringAsync(ct);
        if (string.IsNullOrWhiteSpace(jwksJson))
        {
            return [];
        }

        var jwks = new JsonWebKeySet(jwksJson);
        return jwks.GetSigningKeys();
    }

    private static string? GetClaimValue(ClaimsIdentity identity, string claimType) =>
        identity.Claims.FirstOrDefault(c => c.Type == claimType)?.Value;

    private static bool IsTrueClaimValue(string? value) =>
        string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);

    private static bool IsSafeTenantSegment(string? tid) =>
        !string.IsNullOrWhiteSpace(tid)
        && !tid.Contains('/')
        && !tid.Contains('\\')
        && !tid.Contains('?')
        && !tid.Contains('#')
        && !tid.Contains("..", StringComparison.Ordinal)
        && !tid.Any(char.IsWhiteSpace);
}
