using System.Security.Cryptography.X509Certificates;
using Core.Application.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using ITfoxtec.Identity.Saml2;
using ITfoxtec.Identity.Saml2.MvcCore;
using ITfoxtec.Identity.Saml2.Schemas;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Implements SAML Service Provider flows using ITfoxtec.Identity.Saml2.
/// Generates login requests and parses IdP responses.
/// </summary>
public class SamlClientService : ISamlClientService
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IIdEncryptionService _idEncryption;

    public SamlClientService(
        IHttpContextAccessor httpContextAccessor,
        IIdEncryptionService idEncryption
    )
    {
        _httpContextAccessor = httpContextAccessor;
        _idEncryption = idEncryption;
    }

    public Task<IActionResult> CreateLoginRequestAsync(
        IdentityProvider provider,
        string? relayState = null
    )
    {
        ValidateProvider(provider);

        var request = _httpContextAccessor.HttpContext!.Request;
        var config = CreateSaml2Configuration(provider, request.Host.Value ?? string.Empty, request.Scheme);

        var saml2AuthnRequest = new Saml2AuthnRequest(config)
        {
            AssertionConsumerServiceUrl = new Uri(
                $"{request.Scheme}://{request.Host}/api/v1/auth/saml/acs/{_idEncryption.Encrypt(provider.Id)}"
            ),
        };

        var binding = new Saml2RedirectBinding();
        binding.Bind(saml2AuthnRequest);

        if (!string.IsNullOrEmpty(relayState))
        {
            binding.RelayState = relayState;
        }

        return Task.FromResult<IActionResult>(binding.ToActionResult());
    }

    public Task<(
        System.Security.Claims.ClaimsPrincipal Principal,
        string? RelayState
    )> ValidateAssertionAsync(IdentityProvider provider, HttpRequest request)
    {
        ValidateProvider(provider);

        var config = CreateSaml2Configuration(provider, request.Host.Value ?? string.Empty, request.Scheme);

        var saml2AuthnResponse = new Saml2AuthnResponse(config);

        var binding = new Saml2PostBinding();
        binding.ReadSamlResponse(request.ToGenericHttpRequest(), saml2AuthnResponse);

        if (saml2AuthnResponse.Status != Saml2StatusCodes.Success)
        {
            throw new InvalidOperationException(
                $"SAML Response status: {saml2AuthnResponse.Status}"
            );
        }

        binding.Unbind(request.ToGenericHttpRequest(), saml2AuthnResponse);

        return Task.FromResult<(System.Security.Claims.ClaimsPrincipal Principal, string? RelayState)>(
            (
                new System.Security.Claims.ClaimsPrincipal(saml2AuthnResponse.ClaimsIdentity),
                (string?)binding.RelayState
            )
        );
    }

    private Saml2Configuration CreateSaml2Configuration(
        IdentityProvider provider,
        string host,
        string scheme
    )
    {
        var config = new Saml2Configuration
        {
            Issuer = $"https://{host}",
            SingleSignOnDestination = new Uri(provider.SamlSsoUrl!),
            SignatureValidationCertificates = new List<X509Certificate2>(),
            SignAuthnRequest = true,
            CertificateValidationMode = System
                .ServiceModel
                .Security
                .X509CertificateValidationMode
                .None,
            RevocationMode = X509RevocationMode.NoCheck,
        };

        // Load IdP Public Key to verify the incoming Assertion signature
        if (!string.IsNullOrEmpty(provider.SamlCertificate))
        {
            config.SignatureValidationCertificates.Add(
                X509CertificateLoader.LoadCertificate(Convert.FromBase64String(provider.SamlCertificate))
            );
        }

        // Ideally, we'd load an SP private key here to sign the outgoing AuthnRequest
        // For development/testing, SP signing is often disabled or uses a generic cert.
        // We ensure AuthnRequest signing is only enforcing if a backend SP cert is configured
        // in appsettings (omitted here for simplicity, config.SignAuthnRequest = false if missing).

        return config;
    }

    private static void ValidateProvider(IdentityProvider provider)
    {
        if (provider.Protocol != Domain.Enums.AuthProvider.Saml.ToString().ToLower())
            throw new ArgumentException("Provider is not configured for SAML.");

        if (string.IsNullOrEmpty(provider.SamlSsoUrl))
            throw new ArgumentException("SAML SSO URL is required.");

        if (string.IsNullOrEmpty(provider.SamlIdpEntityId))
            throw new ArgumentException("SAML IdP Entity ID is required.");
    }
}
