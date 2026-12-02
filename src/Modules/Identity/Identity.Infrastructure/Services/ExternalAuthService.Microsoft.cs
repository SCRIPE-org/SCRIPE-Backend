using System.Text.RegularExpressions;
using Identity.Application.Abstractions;
using Identity.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Microsoft Entra ID v2.0 ID-token cryptographic validation against Microsoft's published JWKS,
/// enforcing per-tenant issuer template matching, <c>{tid}:{oid}</c> identity keys, and nOAuth defense.
/// </summary>
public sealed partial class ExternalAuthService
{
    private const string MicrosoftDiscoveryUrl =
        "https://login.microsoftonline.com/common/v2.0/.well-known/openid-configuration";
    private const string MicrosoftIssuerTemplateFallback =
        "https://login.microsoftonline.com/{tenantid}/v2.0";

    private static readonly Regex TenantPlaceholderRegex = new(
        @"\{tenant-?id\}",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(100)
    );

    private static readonly HashSet<string> MicrosoftMultiTenantAliases = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "common",
        "organizations",
        "consumers",
    };

    private async Task<ExternalUserInfo?> ValidateMicrosoftTokenAsync(
        string token,
        CancellationToken ct
    )
    {
        var expectedClientId = _settings.Microsoft?.ClientId;
        if (string.IsNullOrWhiteSpace(expectedClientId))
        {
            _logger.LogWarning("Microsoft OAuth ClientId is not configured; rejecting token");
            return null;
        }

        try
        {
            var discovery = await FetchDiscoveryAsync(MicrosoftDiscoveryUrl, ct);
            if (discovery is null || string.IsNullOrWhiteSpace(discovery.Value.JwksUri))
            {
                _logger.LogWarning("Microsoft OIDC discovery failed or omitted jwks_uri");
                return null;
            }

            var signingKeys = await FetchJwksKeysAsync(discovery.Value.JwksUri, ct);
            if (signingKeys.Count == 0)
            {
                _logger.LogWarning("Microsoft JWKS returned no signing keys");
                return null;
            }

            var issuerTemplate =
                !string.IsNullOrWhiteSpace(discovery.Value.Issuer)
                && TenantPlaceholderRegex.IsMatch(discovery.Value.Issuer)
                    ? discovery.Value.Issuer
                    : MicrosoftIssuerTemplateFallback;

            var configuredTenant = _settings.Microsoft?.TenantId?.Trim();
            var requireSpecificTenant =
                !string.IsNullOrWhiteSpace(configuredTenant)
                && !MicrosoftMultiTenantAliases.Contains(configuredTenant);

            var validationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                IssuerValidator = (tokenIssuer, securityToken, _) =>
                    ValidateMicrosoftIssuer(
                        tokenIssuer,
                        securityToken,
                        issuerTemplate,
                        requireSpecificTenant ? configuredTenant : null
                    ),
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
                    "Microsoft ID token cryptographic validation failed: {Reason}",
                    result.Exception?.Message ?? "invalid token"
                );
                return null;
            }

            var tid = GetClaimValue(result.ClaimsIdentity, "tid");
            var oid = GetClaimValue(result.ClaimsIdentity, "oid");
            if (string.IsNullOrWhiteSpace(tid) || string.IsNullOrWhiteSpace(oid))
            {
                _logger.LogWarning("Microsoft ID token missing required tid or oid claim");
                return null;
            }

            // Never use mail / upn / preferred_username (Entra nOAuth takeover vector).
            // Only the explicit email claim may be treated as verified when xms_edov or email_verified proves it.
            var email = GetClaimValue(result.ClaimsIdentity, "email");
            var xmsEdov = GetClaimValue(result.ClaimsIdentity, "xms_edov");
            var emailVerifiedClaim = GetClaimValue(result.ClaimsIdentity, "email_verified");
            var emailVerified =
                !string.IsNullOrWhiteSpace(email)
                && (
                    IsTrueClaimValue(xmsEdov)
                    || string.Equals(xmsEdov, "1", StringComparison.Ordinal)
                    || IsTrueClaimValue(emailVerifiedClaim)
                );

            return new ExternalUserInfo(
                ProviderId: $"{tid}:{oid}",
                Provider: AuthProvider.Microsoft,
                Email: email,
                EmailVerified: emailVerified,
                FirstName: GetClaimValue(result.ClaimsIdentity, "given_name"),
                LastName: GetClaimValue(result.ClaimsIdentity, "family_name"),
                ImageUrl: null
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Error validating Microsoft token: {Reason}", ex.Message);
            return null;
        }
    }

    private static string ValidateMicrosoftIssuer(
        string tokenIssuer,
        SecurityToken securityToken,
        string issuerTemplate,
        string? requiredTenantId
    )
    {
        var tid = (securityToken as JsonWebToken)
            ?.Claims.FirstOrDefault(c => c.Type == "tid")
            ?.Value;

        if (!IsSafeTenantSegment(tid))
        {
            throw new SecurityTokenInvalidIssuerException(
                "Microsoft ID token is missing a valid tenant identifier (tid)."
            )
            {
                InvalidIssuer = tokenIssuer,
            };
        }

        if (
            requiredTenantId is not null
            && !string.Equals(tid, requiredTenantId, StringComparison.OrdinalIgnoreCase)
        )
        {
            throw new SecurityTokenInvalidIssuerException(
                "Microsoft ID token tenant does not match the configured Entra tenant."
            )
            {
                InvalidIssuer = tokenIssuer,
            };
        }

        var expectedIssuer = TenantPlaceholderRegex.Replace(issuerTemplate, tid!);
        if (!string.Equals(tokenIssuer, expectedIssuer, StringComparison.Ordinal))
        {
            throw new SecurityTokenInvalidIssuerException(
                "Microsoft ID token issuer does not match the templated issuer for its tenant."
            )
            {
                InvalidIssuer = tokenIssuer,
            };
        }

        return tokenIssuer;
    }
}
