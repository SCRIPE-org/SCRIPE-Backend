using System.Net.Http.Headers;
using System.Text.Json;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Claim resolution for <see cref="OidcClientService"/>: OIDC ID-token + UserInfo fallback and pure OAuth2
/// profile resolution (including GitHub's verified primary email).
/// </summary>
public sealed partial class OidcClientService
{
    private sealed record ResolvedIdentity(
        string Subject,
        string? Email,
        bool EmailVerified,
        bool MfaSatisfied,
        string? Name
    );

    private async Task<ResolvedIdentity> ResolveOidcIdentityAsync(
        IdentityProvider idp,
        ProviderEndpoints endpoints,
        TokenExchangeResult tokens,
        ExternalAuthStateTicket ticket,
        Dictionary<string, string> claimMapping,
        CancellationToken ct
    )
    {
        if (string.IsNullOrEmpty(tokens.IdToken))
            throw new InvalidOperationException(
                "Token endpoint response did not include an id_token"
            );

        var claims = await ValidateAndDecodeIdTokenClaimsAsync(
            tokens.IdToken,
            idp,
            endpoints,
            ticket.Nonce,
            ct
        );

        var subject = GetClaimValue(claims, claimMapping, "sub");
        var email = GetClaimValue(claims, claimMapping, "email");

        // UserInfo is a claim fallback only: the validated ID token stays authoritative, and the userinfo
        // subject must match the token subject (OIDC Core 5.3.2).
        if (
            (
                string.IsNullOrEmpty(subject)
                || string.IsNullOrEmpty(email)
                || !IsEmailVerified(claims, claimMapping)
            )
            && !string.IsNullOrEmpty(endpoints.UserInfoEndpoint)
            && !string.IsNullOrEmpty(tokens.AccessToken)
        )
        {
            var userInfo = await FetchUserInfoClaimsAsync(
                endpoints.UserInfoEndpoint,
                tokens.AccessToken,
                ct
            );
            var userInfoSubject = userInfo?.First("sub");
            var tokenSubject = claims.First("sub");
            if (
                userInfo is not null
                && (
                    tokenSubject is null
                    || userInfoSubject is null
                    || string.Equals(tokenSubject, userInfoSubject, StringComparison.Ordinal)
                )
            )
            {
                MergeMissing(claims, userInfo);
                subject = GetClaimValue(claims, claimMapping, "sub");
                email = GetClaimValue(claims, claimMapping, "email");
            }
            else if (userInfo is not null)
            {
                _logger.LogWarning(
                    "UserInfo subject mismatch for provider {ProviderId}; ignoring UserInfo claims",
                    idp.Id
                );
            }
        }

        if (string.IsNullOrEmpty(subject))
            throw new InvalidOperationException("ID token missing 'sub' claim");

        return new ResolvedIdentity(
            subject,
            email,
            EmailVerified: !string.IsNullOrEmpty(email) && IsEmailVerified(claims, claimMapping),
            MfaSatisfied: IsMfaSatisfied(claims),
            Name: GetClaimValue(claims, claimMapping, "name")
                ?? GetClaimValue(claims, claimMapping, "preferred_username")
        );
    }

    private async Task<ResolvedIdentity> ResolveOAuth2IdentityAsync(
        IdentityProvider idp,
        ProviderEndpoints endpoints,
        TokenExchangeResult tokens,
        Dictionary<string, string> claimMapping,
        CancellationToken ct
    )
    {
        if (string.IsNullOrEmpty(tokens.AccessToken))
            throw new InvalidOperationException(
                "Token endpoint response did not include an access_token"
            );
        if (string.IsNullOrEmpty(endpoints.UserInfoEndpoint))
        {
            throw new InvalidOperationException(
                "Identity provider UserInformationEndpoint is required for OAuth2 providers"
            );
        }

        var claims = await FetchUserInfoClaimsAsync(
            endpoints.UserInfoEndpoint,
            tokens.AccessToken,
            ct
        ) ?? throw new InvalidOperationException("User information endpoint returned no profile");

        // Pure OAuth2 has no "sub": default to the provider's stable numeric/opaque id (GitHub "id").
        var subject = GetClaimValue(claims, claimMapping, "sub")
            ?? claims.First("id")
            ?? claims.First("user_id")
            ?? throw new InvalidOperationException(
                "OAuth2 profile is missing a stable user identifier"
            );

        var email = GetClaimValue(claims, claimMapping, "email");
        var emailVerified = !string.IsNullOrEmpty(email) && IsEmailVerified(claims, claimMapping);

        if (IsGitHubApi(endpoints.UserInfoEndpoint))
        {
            // The public /user email is NOT proof of ownership: only the verified primary entry of
            // /user/emails is trusted.
            var verified = await FetchGitHubVerifiedPrimaryEmailAsync(
                endpoints.UserInfoEndpoint,
                tokens.AccessToken,
                ct
            );
            email = verified;
            emailVerified = verified is not null;
        }

        return new ResolvedIdentity(
            subject,
            email,
            emailVerified,
            MfaSatisfied: false, // a bare OAuth2 access token carries no authentication-context information
            Name: GetClaimValue(claims, claimMapping, "name") ?? claims.First("login")
        );
    }

    private async Task<ClaimBag?> FetchUserInfoClaimsAsync(
        string userInfoEndpoint,
        string accessToken,
        CancellationToken ct
    )
    {
        var safeEndpoint = RequireSafeExternalUrl("UserInfoEndpoint", userInfoEndpoint);
        using var request = CreateBearerRequest(safeEndpoint, accessToken);
        using var response = await _httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning(
                "UserInfo request failed with HTTP {Status}",
                (int)response.StatusCode
            );
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            return Flatten(doc.RootElement);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<string?> FetchGitHubVerifiedPrimaryEmailAsync(
        string userEndpoint,
        string accessToken,
        CancellationToken ct
    )
    {
        using var request = CreateBearerRequest(userEndpoint.TrimEnd('/') + "/emails", accessToken);
        using var response = await _httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
            return null;

        try
        {
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return null;

            string? anyVerified = null;
            foreach (var entry in doc.RootElement.EnumerateArray())
            {
                if (
                    !entry.TryGetProperty("verified", out var verified)
                    || verified.ValueKind != JsonValueKind.True
                    || !entry.TryGetProperty("email", out var address)
                    || address.ValueKind != JsonValueKind.String
                )
                {
                    continue;
                }

                if (
                    entry.TryGetProperty("primary", out var primary)
                    && primary.ValueKind == JsonValueKind.True
                )
                    return address.GetString();

                anyVerified ??= address.GetString();
            }

            return anyVerified;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static HttpRequestMessage CreateBearerRequest(string url, string accessToken)
    {
        // Per-request headers: never mutate the shared HttpClient.DefaultRequestHeaders.
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.UserAgent.ParseAdd("SCRIPE-SSO/1.0"); // GitHub rejects requests without a User-Agent
        return request;
    }

    private static bool IsGitHubApi(string endpoint) =>
        Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)
        && string.Equals(uri.Host, "api.github.com", StringComparison.OrdinalIgnoreCase);
}
