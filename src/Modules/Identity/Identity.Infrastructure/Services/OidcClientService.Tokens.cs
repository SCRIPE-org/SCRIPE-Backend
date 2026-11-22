using System.Security.Cryptography;
using System.Text;
using Identity.Domain.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Identity.Infrastructure.Services;

/// <summary>
/// ID-token cryptographic verification and nonce binding for <see cref="OidcClientService"/>.
/// </summary>
public sealed partial class OidcClientService
{
    /// <summary>
    /// Validates the ID token (signature, issuer, audience, lifetime) with <see cref="JsonWebTokenHandler"/>, which —
    /// unlike <c>JwtSecurityTokenHandler</c> — never remaps claim types, so <c>sub</c>, <c>email</c>,
    /// <c>email_verified</c>, <c>amr</c> and <c>acr</c> are preserved verbatim. Also enforces the stored nonce.
    /// </summary>
    private async Task<ClaimBag> ValidateAndDecodeIdTokenClaimsAsync(
        string idToken,
        IdentityProvider idp,
        ProviderEndpoints endpoints,
        string? expectedNonce,
        CancellationToken ct
    )
    {
        if (string.IsNullOrEmpty(endpoints.JwksUri))
        {
            throw new InvalidOperationException(
                "Identity provider discovery document did not include a jwks_uri; cannot verify ID token signature"
            );
        }

        var safeJwksUri = RequireSafeExternalUrl("jwks_uri", endpoints.JwksUri);
        var jwksJson = await _httpClient.GetStringAsync(safeJwksUri, ct);
        var jwks = new JsonWebKeySet(jwksJson);

        var validationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidAudience = idp.ClientId,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            RequireSignedTokens = true,
            IssuerSigningKeys = jwks.GetSigningKeys(),
            ClockSkew = TimeSpan.FromMinutes(2),
        };

        var issuer = endpoints.Issuer;
        if (!string.IsNullOrEmpty(issuer) && TenantIdPlaceholder.IsMatch(issuer))
        {
            // Entra ID template issuer: the real issuer embeds the token's own tenant id ("tid").
            validationParameters.IssuerValidator = (tokenIssuer, securityToken, _) =>
            {
                var tid = (securityToken as JsonWebToken)
                    ?.Claims.FirstOrDefault(c => c.Type == "tid")
                    ?.Value;
                if (!IsSafeTenantSegment(tid))
                {
                    throw new SecurityTokenInvalidIssuerException(
                        "ID token is missing a valid tenant identifier (tid)"
                    )
                    {
                        InvalidIssuer = tokenIssuer,
                    };
                }

                var expected = TenantIdPlaceholder.Replace(issuer, tid!);
                if (!string.Equals(tokenIssuer, expected, StringComparison.Ordinal))
                {
                    throw new SecurityTokenInvalidIssuerException(
                        "ID token issuer does not match the templated issuer for its tenant"
                    )
                    {
                        InvalidIssuer = tokenIssuer,
                    };
                }

                return tokenIssuer;
            };
        }
        else
        {
            validationParameters.ValidIssuer = issuer;
        }

        var handler = new JsonWebTokenHandler();
        var result = await handler.ValidateTokenAsync(idToken, validationParameters);
        if (!result.IsValid)
        {
            _logger.LogWarning(
                result.Exception,
                "ID token validation failed for provider {ProviderId}",
                idp.Id
            );
            throw new InvalidOperationException(
                "ID token signature/issuer/audience validation failed",
                result.Exception
            );
        }

        var bag = new ClaimBag();
        foreach (var claim in result.ClaimsIdentity.Claims)
            bag.Add(claim.Type, claim.Value);

        if (!string.IsNullOrEmpty(expectedNonce))
        {
            var tokenNonce = bag.First("nonce");
            if (
                tokenNonce is null
                || !CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(tokenNonce),
                    Encoding.UTF8.GetBytes(expectedNonce)
                )
            )
            {
                throw new InvalidOperationException(
                    "ID token nonce does not match the login request"
                );
            }
        }

        return bag;
    }

    private static bool IsSafeTenantSegment(string? tid) =>
        !string.IsNullOrWhiteSpace(tid)
        && !tid.Contains('/')
        && !tid.Contains('\\')
        && !tid.Contains('?')
        && !tid.Contains('#')
        && !tid.Contains("..", StringComparison.Ordinal)
        && !tid.Any(char.IsWhiteSpace);
}
