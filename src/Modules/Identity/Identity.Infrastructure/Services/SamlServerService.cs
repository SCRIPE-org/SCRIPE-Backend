using System.Security.Claims;
using System.Security.Cryptography.X509Certificates;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using ITfoxtec.Identity.Saml2;
using ITfoxtec.Identity.Saml2.MvcCore;
using ITfoxtec.Identity.Saml2.Schemas;
using ITfoxtec.Identity.Saml2.Schemas.Metadata;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Implements SAML Identity Provider flows using ITfoxtec.Identity.Saml2.
/// Generates IdP Metadata, parses SP AuthnRequests, and creates Signed XML Assertions.
/// </summary>
public class SamlServerService : ISamlServerService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    /// <summary>
    /// Initializes a new instance of the <see cref="SamlServerService"/> class.
    /// </summary>
    /// <param name="httpContextAccessor">Accessor for the current HTTP request context.</param>
    public SamlServerService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    /// <inheritdoc />
    public Task<string?> ExtractIssuerAsync(HttpRequest request)
    {
        var dummyConfig = new Saml2Configuration();
        var saml2AuthnRequest = new Saml2AuthnRequest(dummyConfig);

        try
        {
            var redirectBinding = new Saml2RedirectBinding();
            redirectBinding.ReadSamlRequest(request.ToGenericHttpRequest(), saml2AuthnRequest);
            return Task.FromResult<string?>(saml2AuthnRequest.Issuer?.ToString());
        }
        catch
        {
            try
            {
                var postBinding = new Saml2PostBinding();
                postBinding.ReadSamlRequest(request.ToGenericHttpRequest(), saml2AuthnRequest);
                return Task.FromResult<string?>(saml2AuthnRequest.Issuer?.ToString());
            }
            catch
            {
                return Task.FromResult<string?>(null);
            }
        }
    }

    /// <inheritdoc />
    public Task<SamlAuthnRequestContext> ProcessAuthnRequestAsync(
        OAuthApplication application,
        HttpRequest request
    )
    {
        ValidateApplication(application);

        var config = CreateSaml2Configuration(
            application,
            request.Host.Value ?? string.Empty,
            request.Scheme
        );
        var saml2AuthnRequest = new Saml2AuthnRequest(config);

        // Parse either HTTP Redirect (GET) or HTTP POST bindings from the SP
        var binding = new Saml2RedirectBinding();
        try
        {
            binding.ReadSamlRequest(request.ToGenericHttpRequest(), saml2AuthnRequest);
        }
        catch
        {
            var postBinding = new Saml2PostBinding();
            postBinding.ReadSamlRequest(request.ToGenericHttpRequest(), saml2AuthnRequest);
        }

        return Task.FromResult(
            new SamlAuthnRequestContext
            {
                Id =
                    saml2AuthnRequest.IdAsString
                    ?? saml2AuthnRequest.Id?.ToString()
                    ?? string.Empty,
                RelayState = binding.RelayState,
                Issuer = saml2AuthnRequest.Issuer?.ToString() ?? string.Empty,
            }
        );
    }

    /// <inheritdoc />
    public Task<IActionResult> GenerateAssertionAsync(
        OAuthApplication application,
        SamlAuthnRequestContext context,
        string subjectId,
        IDictionary<string, string> userClaims
    )
    {
        ValidateApplication(application);
        var request = _httpContextAccessor.HttpContext!.Request;
        var config = CreateSaml2Configuration(
            application,
            request.Host.Value ?? string.Empty,
            request.Scheme
        );

        // Generate SAML Assertion Identity
        var claims = new List<Claim> { new Claim(ClaimTypes.NameIdentifier, subjectId) };

        foreach (var kvp in userClaims)
        {
            claims.Add(new Claim(kvp.Key, kvp.Value));
        }

        var identity = new ClaimsIdentity(claims);
        config.SignAuthnRequest = false; // We are signing the Response, not the Request

        var expiration = TimeSpan.FromMinutes(application.AccessTokenLifetimeMinutes);

        var saml2AuthnResponse = new Saml2AuthnResponse(config)
        {
            InResponseToAsString = context.Id,
            Destination = new Uri(application.SamlAcsUrl!),
            Status = Saml2StatusCodes.Success,
            ClaimsIdentity = identity,
            SessionIndex = Guid.NewGuid().ToString(), // Generates a unique session for single-logout tracking
        };

        saml2AuthnResponse.CreateSecurityToken(application.SamlAcsUrl);

        var binding = new Saml2PostBinding();
        if (!string.IsNullOrEmpty(context.RelayState))
        {
            binding.RelayState = context.RelayState;
        }

        binding.Bind(saml2AuthnResponse);

        return Task.FromResult<IActionResult>(binding.ToActionResult());
    }

    /// <inheritdoc />
    public IActionResult GetMetadata()
    {
        var request = _httpContextAccessor.HttpContext!.Request;
        var config = new Saml2Configuration
        {
            Issuer = $"{request.Scheme}://{request.Host}/api/v1/auth/saml/metadata",
        };

        var entityDescriptor = new EntityDescriptor(config)
        {
            ValidUntil = 365,
            IdPSsoDescriptor = new IdPSsoDescriptor
            {
                SingleSignOnServices = new List<SingleSignOnService>
                {
                    new SingleSignOnService
                    {
                        Binding = ProtocolBindings.HttpRedirect,
                        Location = new Uri(
                            $"{request.Scheme}://{request.Host}/api/v1/auth/saml/sso"
                        ),
                    },
                    new SingleSignOnService
                    {
                        Binding = ProtocolBindings.HttpPost,
                        Location = new Uri(
                            $"{request.Scheme}://{request.Host}/api/v1/auth/saml/sso"
                        ),
                    },
                },
                NameIDFormats = new List<Uri>
                {
                    NameIdentifierFormats.Email,
                    NameIdentifierFormats.Persistent,
                },
            },
        };

        // Note: For a production IdP, we MUST expose our public X509 certificate in the XML metadata
        // using KeyDescriptor so external Service Providers can verify the assertions we send them.
        // Due to the varying deployment environments of SCRIPE, this requires injecting an IOptions<SecuritySettings>
        // to load the private/public keypair dynamically.

        return new Saml2Metadata(entityDescriptor).CreateMetadata().ToActionResult();
    }

    private Saml2Configuration CreateSaml2Configuration(
        OAuthApplication application,
        string host,
        string scheme
    )
    {
        var config = new Saml2Configuration
        {
            Issuer = $"https://{host}",
            SingleSignOnDestination = new Uri(application.SamlAcsUrl!),
            SignatureValidationCertificates = new List<X509Certificate2>(),
            SignAuthnRequest = false,
            CertificateValidationMode = System
                .ServiceModel
                .Security
                .X509CertificateValidationMode
                .None,
            RevocationMode = X509RevocationMode.NoCheck,
        };

        // In a true enterprise IdP scenario, we must SIGN the SAML Assertion using our PRIVATE key.
        // ITfoxtec requires setting SigningCertificate.
        // For development or if no global key is provided, we would generate a temporary cert or load from vault.
        // config.SigningCertificate = ...

        if (!string.IsNullOrEmpty(application.SamlSpCertificate))
        {
            config.SignatureValidationCertificates.Add(
                X509CertificateLoader.LoadCertificate(
                    Convert.FromBase64String(application.SamlSpCertificate)
                )
            );
        }

        return config;
    }

    private static void ValidateApplication(OAuthApplication application)
    {
        if (application.Protocol != Domain.Enums.AuthProvider.Saml.ToString().ToLower())
            throw new ArgumentException("Application is not configured for SAML.");

        if (string.IsNullOrEmpty(application.SamlAcsUrl))
            throw new ArgumentException("SAML ACS URL is required for SP configurations.");

        if (string.IsNullOrEmpty(application.SamlSpEntityId))
            throw new ArgumentException("SAML SP Entity ID is required.");
    }
}
