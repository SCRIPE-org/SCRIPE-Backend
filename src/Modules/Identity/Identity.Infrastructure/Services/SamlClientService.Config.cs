using System.Security.Claims;
using System.Security.Cryptography.X509Certificates;
using Core.Application.Common;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Domain.Entities;
using ITfoxtec.Identity.Saml2;
using Microsoft.AspNetCore.Http;
using Microsoft.IdentityModel.Tokens.Saml2;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Configuration, URL / origin resolution and AuthnContext extraction helpers for <see cref="SamlClientService"/>.
/// </summary>
public partial class SamlClientService
{
    /// <summary>
    /// Validated frontend origin the ACS redirects back to: the caller-supplied origin when the platform allow-list accepts
    /// it, otherwise the tenant frontend (tenant providers) or the platform frontend (global providers).
    /// </summary>
    private async Task<string> ResolveReturnOriginAsync(
        IdentityProvider provider,
        string? redirectUri,
        CancellationToken ct
    )
    {
        if (
            !string.IsNullOrWhiteSpace(redirectUri)
            && Uri.TryCreate(redirectUri, UriKind.Absolute, out var candidate)
            && (candidate.Scheme == Uri.UriSchemeHttps || candidate.Scheme == Uri.UriSchemeHttp)
            && await _redirectUriValidator.IsAllowedAsync(redirectUri, ct)
        )
        {
            return candidate.GetLeftPart(UriPartial.Authority);
        }

        return await ResolveProviderOriginAsync(provider, ct);
    }

    private async Task<IdentityProvider?> GetProviderForPreAuthAsync(
        Guid providerId,
        CancellationToken ct
    )
    {
        using var rlsScope = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "SamlClientService.GetProviderForPreAuth"
        );
        return await _idpRepository.GetByIdAsync(providerId, ct);
    }

    private async Task<string> ResolveProviderFallbackOriginAsync(
        Guid providerId,
        CancellationToken ct
    )
    {
        var provider = await GetProviderForPreAuthAsync(providerId, ct);
        return await ResolveProviderOriginAsync(provider, ct);
    }

    private async Task<string> ResolveProviderOriginAsync(
        IdentityProvider? provider,
        CancellationToken ct
    )
    {
        if (provider?.TenantId is { } tenantId)
        {
            var tenantBase = await _tenantUrlResolver.GetFrontendBaseUrlAsync(tenantId, ct);
            return tenantBase.TrimEnd('/');
        }

        return _tenantUrlResolver.GetPlatformUrl(string.Empty).TrimEnd('/');
    }

    private Result<(string EntityId, string AcsUrl)> ResolveSpUrls(
        HttpRequest request,
        Guid providerId
    )
    {
        var acsPath = AcsRoutePrefix + _idEncryption.Encrypt(providerId);
        var configuredBase = _configuration[SpBaseUrlConfigKey]?.Trim().TrimEnd('/');
        if (!string.IsNullOrEmpty(configuredBase))
            return Result.Success((configuredBase, configuredBase + acsPath));

        if (!_allowRequestHostFallback)
        {
            return Result.Failure<(string EntityId, string AcsUrl)>(
                Error.Problem(
                    "Auth.SamlSpBaseUrlMissing",
                    "SAML SP base URL (Saml:SpBaseUrl) must be configured outside Development/Testing."
                )
            );
        }

        var host = request.Host.Value ?? string.Empty;
        return Result.Success<(string EntityId, string AcsUrl)>(
            ($"https://{host}", $"{request.Scheme}://{host}{acsPath}")
        );
    }

    private Result<Saml2Configuration> BuildConfiguration(
        IdentityProvider provider,
        HttpRequest request,
        bool forAcsValidation
    )
    {
        if (!string.Equals(provider.Protocol, SamlProtocol, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<Saml2Configuration>(
                Error.Validation("saml_provider_not_saml", "Provider is not configured for SAML.")
            );
        }

        if (
            string.IsNullOrWhiteSpace(provider.SamlSsoUrl)
            || !Uri.TryCreate(provider.SamlSsoUrl, UriKind.Absolute, out var ssoUri)
            || (
                ssoUri.Scheme != Uri.UriSchemeHttps
                && !(ssoUri.Scheme == Uri.UriSchemeHttp && _allowHttpSsoUrls)
            )
            || !string.IsNullOrEmpty(ssoUri.UserInfo)
        )
        {
            return Result.Failure<Saml2Configuration>(
                Error.Validation("saml_sso_url_invalid", "A valid HTTPS SAML SSO URL is required.")
            );
        }

        if (string.IsNullOrWhiteSpace(provider.SamlIdpEntityId))
        {
            return Result.Failure<Saml2Configuration>(
                Error.Validation("saml_idp_entity_id_required", "SAML IdP Entity ID is required.")
            );
        }

        // Fail closed: an assertion can only be trusted when it is signed by a pinned, parseable, currently valid IdP certificate.
        if (
            !SamlCertificateHelper.TryLoadPublicCertificate(
                provider.SamlCertificate,
                out var idpCertificate
            ) || idpCertificate is null
        )
        {
            return Result.Failure<Saml2Configuration>(
                Error.Validation(
                    "saml_certificate_invalid",
                    "The SAML IdP signing certificate is missing or invalid."
                )
            );
        }

        var nowUtc = DateTime.UtcNow;
        if (
            idpCertificate.NotBefore.ToUniversalTime() > nowUtc
            || idpCertificate.NotAfter.ToUniversalTime() <= nowUtc
        )
        {
            return Result.Failure<Saml2Configuration>(
                Error.Validation(
                    "saml_certificate_expired",
                    "The SAML IdP signing certificate is expired or not yet valid."
                )
            );
        }

        var spUrlsResult = ResolveSpUrls(request, provider.Id);
        if (spUrlsResult.IsFailure)
            return Result.Failure<Saml2Configuration>(spUrlsResult.Error);

        var spUrls = spUrlsResult.Value;
        var config = new Saml2Configuration
        {
            Issuer = spUrls.EntityId,
            AllowedIssuer = provider.SamlIdpEntityId,
            SingleSignOnDestination = ssoUri,
            SignatureValidationCertificates = new List<X509Certificate2> { idpCertificate! },
            SignAuthnRequest = false,
            AudienceRestricted = true,
            CertificateValidationMode = System
                .ServiceModel
                .Security
                .X509CertificateValidationMode
                .None,
            RevocationMode = X509RevocationMode.NoCheck,
        };

        // Audience restriction: only assertions issued for this SP's entity id are accepted.
        config.AllowedAudienceUris.Add(spUrls.EntityId);

        if (!forAcsValidation)
        {
            // Only sign AuthnRequests when a valid SP signing certificate is configured.
            var spCertificate = SamlCertificateHelper.GetConfiguredSpSigningCertificate(
                _configuration
            );
            if (spCertificate is not null)
            {
                config.SigningCertificate = spCertificate;
                config.SignAuthnRequest = true;
            }
        }

        return config;
    }

    private static List<string> ExtractAuthnContextClassRefs(Saml2AuthnResponse response)
    {
        var classRefs = new List<string>();

        var statements = response.Saml2SecurityToken?.Assertion?.Statements;
        if (statements is not null)
        {
            foreach (var statement in statements.OfType<Saml2AuthenticationStatement>())
            {
                var classRef = statement.AuthenticationContext?.ClassReference?.OriginalString;
                if (!string.IsNullOrWhiteSpace(classRef))
                    classRefs.Add(classRef);
            }
        }

        if (response.ClaimsIdentity is { } identity)
        {
            foreach (var claim in identity.FindAll(ClaimTypes.AuthenticationMethod))
            {
                if (
                    !string.IsNullOrWhiteSpace(claim.Value)
                    && !classRefs.Contains(claim.Value, StringComparer.OrdinalIgnoreCase)
                )
                {
                    classRefs.Add(claim.Value);
                }
            }
        }

        return classRefs;
    }
}
