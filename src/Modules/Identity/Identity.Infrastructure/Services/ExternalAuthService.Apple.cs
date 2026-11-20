using Identity.Application.Abstractions;
using Identity.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Sign in with Apple OIDC ID-token validation against Apple's published JWKS.
/// </summary>
public sealed partial class ExternalAuthService
{
    private const string AppleDiscoveryUrl =
        "https://appleid.apple.com/.well-known/openid-configuration";
    private const string AppleIssuer = "https://appleid.apple.com";

    private async Task<ExternalUserInfo?> ValidateAppleTokenAsync(
        string token,
        CancellationToken ct
    )
    {
        var expectedClientId = _settings.Apple?.ClientId;
        if (string.IsNullOrWhiteSpace(expectedClientId))
        {
            _logger.LogWarning("Apple OAuth ClientId is not configured; rejecting token");
            return null;
        }

        try
        {
            var discovery = await FetchDiscoveryAsync(AppleDiscoveryUrl, ct);
            if (discovery is null || string.IsNullOrWhiteSpace(discovery.Value.JwksUri))
            {
                _logger.LogWarning("Apple OIDC discovery failed or omitted jwks_uri");
                return null;
            }

            var signingKeys = await FetchJwksKeysAsync(discovery.Value.JwksUri, ct);
            if (signingKeys.Count == 0)
            {
                _logger.LogWarning("Apple JWKS returned no signing keys");
                return null;
            }

            var validationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = AppleIssuer,
                ValidateAudience = true,
                ValidAudience = expectedClientId,
                ValidateLifetime = true,
                RequireExpirationTime = true,
                ValidateIssuerSigningKey = true,
                RequireSignedTokens = true,
                IssuerSigningKeys = signingKeys,
                ClockSkew = TimeSpan.FromMinutes(2),
            };

            var handler = new JsonWebTokenHandler();
            var result = await handler.ValidateTokenAsync(token, validationParameters);
            if (!result.IsValid || result.ClaimsIdentity is null)
            {
                _logger.LogWarning(
                    "Apple ID token cryptographic validation failed: {Reason}",
                    result.Exception?.Message ?? "invalid token"
                );
                return null;
            }

            var sub = GetClaimValue(result.ClaimsIdentity, "sub");
            if (string.IsNullOrWhiteSpace(sub))
            {
                _logger.LogWarning("Apple ID token missing sub claim");
                return null;
            }

            var email = GetClaimValue(result.ClaimsIdentity, "email");
            var emailVerified =
                !string.IsNullOrWhiteSpace(email)
                && IsTrueClaimValue(GetClaimValue(result.ClaimsIdentity, "email_verified"));

            return new ExternalUserInfo(
                ProviderId: sub,
                Provider: AuthProvider.Apple,
                Email: email,
                EmailVerified: emailVerified,
                FirstName: null,
                LastName: null,
                ImageUrl: null
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Error validating Apple token: {Reason}", ex.Message);
            return null;
        }
    }
}
