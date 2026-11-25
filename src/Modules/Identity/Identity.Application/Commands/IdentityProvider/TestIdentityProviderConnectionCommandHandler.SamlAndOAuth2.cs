using System.Security.Cryptography.X509Certificates;
using Core.Application.Common;
using Identity.Application.DTOs.IdentityProvider;

namespace Identity.Application.Commands.IdentityProvider;

/// <summary>
/// OAuth2 and SAML verification helpers for <see cref="TestIdentityProviderConnectionCommandHandler"/>.
/// </summary>
public sealed partial class TestIdentityProviderConnectionCommandHandler
{
    private async Task<Result<TestConnectionResult>> TestOAuth2Async(
        Identity.Domain.Entities.IdentityProvider provider,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(provider.AuthorizationEndpoint))
            return Fail("Authorization endpoint is missing.");
        if (string.IsNullOrWhiteSpace(provider.TokenEndpoint))
            return Fail("Token endpoint is missing.");
        if (string.IsNullOrWhiteSpace(provider.ClientId))
            return Fail("Client ID is missing.");

        var targets = new List<(string Label, string Url)>
        {
            ("authorization", provider.AuthorizationEndpoint.Trim()),
            ("token", provider.TokenEndpoint.Trim()),
        };
        if (!string.IsNullOrWhiteSpace(provider.UserInformationEndpoint))
            targets.Add(("userinfo", provider.UserInformationEndpoint.Trim()));

        var reachable = new List<string>();
        foreach (var (label, url) in targets)
        {
            var probe = await _probe.GetAsync(url, ct);
            if (!probe.Reached)
                return Fail($"The {label} endpoint is not reachable: {probe.Error}");

            // OAuth2 endpoints legitimately answer a bare GET with 3xx/400/401/405, and POST-only
            // token endpoints (such as GitHub's /login/oauth/access_token) also return 404 to bare GET.
            // Only server faults (5xx), 410 Gone, or 404 on interactive GET endpoints fail the probe.
            if (probe.StatusCode >= 500)
                return Fail($"The {label} endpoint returned HTTP {probe.StatusCode}.");
            if (
                probe.StatusCode == 410
                || (
                    probe.StatusCode == 404
                    && !string.Equals(label, "token", StringComparison.Ordinal)
                )
            )
                return Fail($"The {label} endpoint was not found (HTTP {probe.StatusCode}).");

            reachable.Add(label);
        }

        return new TestConnectionResult(
            IsSuccess: true,
            Message: "OAuth2 endpoints are reachable over HTTPS.",
            DiscoveredIssuer: null,
            DiscoveredEndpoints: reachable
        );
    }

    private async Task<Result<TestConnectionResult>> TestSamlAsync(
        Identity.Domain.Entities.IdentityProvider provider,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(provider.SamlIdpEntityId))
            return Fail("The SAML IdP Entity ID is missing.");
        if (string.IsNullOrWhiteSpace(provider.SamlSsoUrl))
            return Fail("The SAML SSO URL is missing.");
        if (string.IsNullOrWhiteSpace(provider.SamlCertificate))
            return Fail(
                "The SAML signing certificate is missing (unsigned assertions are never accepted)."
            );

        X509Certificate2 certificate;
        try
        {
            certificate = LoadCertificate(provider.SamlCertificate);
        }
        catch (Exception ex)
            when (ex is FormatException or System.Security.Cryptography.CryptographicException)
        {
            return Fail(
                "The SAML certificate is not a valid X.509 certificate (PEM or Base64 DER)."
            );
        }

        using (certificate)
        {
            var now = DateTime.UtcNow;
            if (certificate.NotBefore.ToUniversalTime() > now)
                return Fail(
                    $"The SAML certificate is not valid until {certificate.NotBefore.ToUniversalTime():u}."
                );
            if (certificate.NotAfter.ToUniversalTime() <= now)
                return Fail(
                    $"The SAML certificate expired on {certificate.NotAfter.ToUniversalTime():u}."
                );

            var sso = await _probe.GetAsync(provider.SamlSsoUrl.Trim(), ct);
            if (!sso.Reached)
                return Fail($"The SAML SSO URL is not reachable: {sso.Error}");
            if (sso.StatusCode >= 500)
                return Fail($"The SAML SSO URL returned HTTP {sso.StatusCode}.");
            if (sso.StatusCode is 404 or 410)
                return Fail($"The SAML SSO URL was not found (HTTP {sso.StatusCode}).");

            var expiresIn = certificate.NotAfter.ToUniversalTime() - now;
            var message = "SAML certificate parsed and SSO URL reachable.";
            if (expiresIn <= CertificateExpiryWarning)
                message +=
                    $" Warning: the certificate expires in {(int)expiresIn.TotalDays} day(s).";

            return new TestConnectionResult(
                IsSuccess: true,
                Message: message,
                DiscoveredIssuer: provider.SamlIdpEntityId,
                DiscoveredEndpoints:
                [
                    "sso",
                    $"certificate: {certificate.Subject}",
                    $"valid until {certificate.NotAfter.ToUniversalTime():yyyy-MM-dd}",
                ]
            );
        }
    }

    internal static X509Certificate2 LoadCertificate(string raw)
    {
        var base64 = raw.Replace(
                "-----BEGIN CERTIFICATE-----",
                string.Empty,
                StringComparison.Ordinal
            )
            .Replace("-----END CERTIFICATE-----", string.Empty, StringComparison.Ordinal);
        base64 = new string(base64.Where(c => !char.IsWhiteSpace(c)).ToArray());
        return X509CertificateLoader.LoadCertificate(Convert.FromBase64String(base64));
    }

    private static Result<TestConnectionResult> Fail(string message) =>
        new TestConnectionResult(
            IsSuccess: false,
            Message: message,
            DiscoveredIssuer: null,
            DiscoveredEndpoints: null
        );
}
