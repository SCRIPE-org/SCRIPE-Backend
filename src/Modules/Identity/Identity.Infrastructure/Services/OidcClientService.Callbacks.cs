using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Shared OIDC/OAuth2 callback exchange and return-origin validation helpers for
/// <see cref="OidcClientService"/>.
/// </summary>
public sealed partial class OidcClientService
{
    private async Task<OidcUserInfo> CompleteCallbackWithTicketAsync(
        IdentityProvider idp,
        string protocol,
        ExternalAuthStateTicket ticket,
        string authorizationCode,
        string redirectUri,
        CancellationToken ct
    )
    {
        var endpoints = await ResolveEndpointsAsync(idp, protocol, ct);
        var tokenResult = await ExchangeAuthorizationCodeAsync(
            idp,
            endpoints,
            authorizationCode,
            redirectUri,
            ticket.CodeVerifier
                ?? throw new InvalidOperationException("SSO state is missing its PKCE verifier"),
            ct
        );

        var claimMapping = ParseClaimMapping(idp.ClaimMappingJson);
        var identity =
            protocol == ProtocolOidc
                ? await ResolveOidcIdentityAsync(
                    idp,
                    endpoints,
                    tokenResult,
                    ticket,
                    claimMapping,
                    ct
                )
                : await ResolveOAuth2IdentityAsync(idp, endpoints, tokenResult, claimMapping, ct);

        _logger.LogInformation(
            "{Protocol} callback successful for provider {ProviderId}, purpose {Purpose}",
            protocol,
            idp.Id,
            ticket.Purpose
        );

        return new OidcUserInfo
        {
            Subject = identity.Subject,
            Email = identity.Email,
            EmailVerified = identity.EmailVerified,
            MfaSatisfied = identity.MfaSatisfied,
            Name = identity.Name,
            ProviderName = idp.Slug,
            IdentityProviderId = idp.Id,
            TenantId = idp.TenantId,
            TrustIdpMfa = idp.TrustIdpMfa,
            EnabledForOperationalUsers = idp.EnabledForOperationalUsers,
            EnabledForCustomerAccounts = idp.EnabledForCustomerAccounts,
            Purpose = ticket.Purpose,
            LinkUserId = ticket.LinkUserId,
            LinkTenantId = ticket.LinkTenantId,
            ReturnOrigin = ticket.ReturnOrigin,
            ReturnPath = ticket.ReturnPath,
            TargetTenantId = ticket.TargetTenantId,
            TargetTenantCode = ticket.TargetTenantCode,
            StaySignedIn = ticket.StaySignedIn,
            ExpectedPrincipalType = ticket.ExpectedPrincipalType,
            Protocol = protocol,
            BrowserBindingHash = ticket.BrowserBindingHash,
        };
    }

    private async Task<string?> ResolveValidatedReturnOriginAsync(
        IdentityProvider idp,
        string callbackUrl,
        string? explicitReturnOrigin,
        CancellationToken ct
    )
    {
        if (!string.IsNullOrWhiteSpace(explicitReturnOrigin))
        {
            if (
                !Uri.TryCreate(explicitReturnOrigin, UriKind.Absolute, out var explicitUri)
                || !await _redirectUriValidator.IsAllowedAsync(explicitReturnOrigin, ct)
            )
            {
                throw new InvalidOperationException("Return origin is not allowed");
            }

            return explicitUri.GetLeftPart(UriPartial.Authority);
        }

        if (
            !string.IsNullOrWhiteSpace(callbackUrl)
            && !IsCanonicalApiOidcCallbackPath(callbackUrl)
            && Uri.TryCreate(callbackUrl, UriKind.Absolute, out var callbackUri)
            && await _redirectUriValidator.IsAllowedAsync(callbackUrl, ct)
        )
        {
            return callbackUri.GetLeftPart(UriPartial.Authority);
        }

        if (_tenantUrlResolver is not null)
        {
            var resolved = idp.TenantId.HasValue
                ? await _tenantUrlResolver.GetFrontendBaseUrlAsync(idp.TenantId.Value, ct)
                : _tenantUrlResolver.GetPlatformUrl(string.Empty);
            if (
                !string.IsNullOrWhiteSpace(resolved)
                && Uri.TryCreate(resolved, UriKind.Absolute, out var resolvedUri)
            )
            {
                return resolvedUri.GetLeftPart(UriPartial.Authority);
            }
        }

        return null;
    }

    private bool IsTrustedCanonicalApiCallback(string callbackUrl)
    {
        if (!IsCanonicalApiOidcCallbackPath(callbackUrl))
            return false;

        var configuredBase = _configuration?["Saml:SpBaseUrl"]?.Trim().TrimEnd('/');
        if (
            !string.IsNullOrEmpty(configuredBase)
            && string.Equals(
                callbackUrl.TrimEnd('/'),
                configuredBase + "/api/v1/auth/oidc/callback",
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return true;
        }

        var authBase = _configuration?["Tenancy:AuthBaseUrl"]?.Trim().TrimEnd('/');
        if (
            !string.IsNullOrEmpty(authBase)
            && string.Equals(
                callbackUrl.TrimEnd('/'),
                authBase + "/api/v1/auth/oidc/callback",
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return true;
        }

        return false;
    }

    private static bool IsCanonicalApiOidcCallbackPath(string uriString) =>
        Uri.TryCreate(uriString, UriKind.Absolute, out var uri)
        && uri.AbsolutePath.TrimEnd('/')
            .Equals("/api/v1/auth/oidc/callback", StringComparison.OrdinalIgnoreCase);
}
