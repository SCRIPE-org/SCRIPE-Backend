using System.Security.Claims;
using System.Security.Cryptography.X509Certificates;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using ITfoxtec.Identity.Saml2;
using ITfoxtec.Identity.Saml2.MvcCore;
using ITfoxtec.Identity.Saml2.Schemas;
using ITfoxtec.Identity.Saml2.Schemas.Metadata;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Implements SAML Identity Provider flows using ITfoxtec.Identity.Saml2.
/// Generates IdP Metadata, parses and validates SP AuthnRequests against the registered application, and creates signed
/// XML Assertions using the platform signing certificate (<c>Security:SigningCertificatePfxBase64</c>).
/// </summary>
public partial class SamlServerService : ISamlServerService
{
    private const string IdpEntityIdConfigKey = "Saml:IdpEntityId";
    private const string SsoRoute = "/api/v1/auth/saml/sso";
    private const string MetadataRoute = "/api/v1/auth/saml/metadata";

    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<SamlServerService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="SamlServerService"/> class.
    /// </summary>
    /// <param name="httpContextAccessor">Accessor for the current HTTP request context.</param>
    /// <param name="configuration">Application configuration (signing certificate, entity id).</param>
    /// <param name="environment">Host environment (controls the Development certificate fallback).</param>
    /// <param name="logger">Logger for validation failures.</param>
    public SamlServerService(
        IHttpContextAccessor httpContextAccessor,
        IConfiguration configuration,
        IHostEnvironment environment,
        ILogger<SamlServerService> logger
    )
    {
        _httpContextAccessor = httpContextAccessor;
        _configuration = configuration;
        _environment = environment;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<string?> ExtractIssuerAsync(HttpRequest request)
    {
        try
        {
            var saml2AuthnRequest = new Saml2AuthnRequest(new Saml2Configuration());
            await ReadRequestAsync(request, saml2AuthnRequest);
            return saml2AuthnRequest.Issuer?.ToString();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<Result<SamlAuthnRequestContext>> ProcessAuthnRequestAsync(
        OAuthApplication application,
        HttpRequest request
    )
    {
        var validation = ValidateApplication(application);
        if (validation is not null)
            return Result.Failure<SamlAuthnRequestContext>(validation);

        var configResult = CreateSaml2Configuration(
            application,
            request,
            enforceSpSignatureIfConfigured: true
        );
        if (!configResult.IsSuccess)
            return Result.Failure<SamlAuthnRequestContext>(configResult.Error);

        try
        {
            var config = configResult.Value;
            var saml2AuthnRequest = new Saml2AuthnRequest(config);
            var binding = await ReadRequestAsync(request, saml2AuthnRequest);

            var issuer = saml2AuthnRequest.Issuer?.ToString() ?? string.Empty;
            if (!string.Equals(issuer, application.SamlSpEntityId, StringComparison.Ordinal))
            {
                return Result.Failure<SamlAuthnRequestContext>(
                    Error.Validation(
                        "SAML_ISSUER_MISMATCH",
                        "The AuthnRequest issuer is not the registered SP."
                    )
                );
            }

            var requestedAcs = saml2AuthnRequest.AssertionConsumerServiceUrl?.AbsoluteUri;
            if (
                requestedAcs is not null
                && !string.Equals(
                    requestedAcs,
                    new Uri(application.SamlAcsUrl!).AbsoluteUri,
                    StringComparison.Ordinal
                )
            )
            {
                return Result.Failure<SamlAuthnRequestContext>(
                    Error.Validation(
                        "SAML_ACS_MISMATCH",
                        "The requested AssertionConsumerServiceURL is not the registered ACS URL."
                    )
                );
            }

            // When the SP registered a certificate its AuthnRequests must be signed: Unbind verifies the signature
            // (and throws for an unsigned / tampered request). Without a registered certificate the request is accepted
            // unsigned, which is safe because the assertion only ever goes to the registered ACS URL.
            if (config.SignatureValidationCertificates.Count > 0)
                await UnbindAsync(request, binding, saml2AuthnRequest);

            return Result.Success(
                new SamlAuthnRequestContext
                {
                    Id = saml2AuthnRequest.IdAsString ?? string.Empty,
                    RelayState = binding.RelayState,
                    Issuer = issuer,
                    RequestedAcsUrl = requestedAcs,
                }
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(
                "Invalid SAML AuthnRequest for application {ApplicationId}: {ExceptionType}",
                application.Id,
                ex.GetType().Name
            );
            return Result.Failure<SamlAuthnRequestContext>(
                Error.Validation(
                    "SAML_INVALID_REQUEST",
                    "The SAML AuthnRequest is invalid or its signature could not be verified."
                )
            );
        }
    }

    /// <inheritdoc />
    public Task<IActionResult> GenerateAssertionAsync(
        OAuthApplication application,
        SamlAuthnRequestContext context,
        string subjectId,
        IDictionary<string, string> userClaims
    )
    {
        var validation = ValidateApplication(application);
        if (validation is not null)
            throw new ArgumentException(validation.Message);

        var request = _httpContextAccessor.HttpContext!.Request;
        var configResult = CreateSaml2Configuration(
            application,
            request,
            enforceSpSignatureIfConfigured: false
        );
        if (!configResult.IsSuccess)
            throw new ArgumentException(configResult.Error.Message);

        var config = configResult.Value;
        // Fails fast (InvalidOperationException) when no signing certificate is configured outside Development.
        config.SigningCertificate = SamlCertificateHelper.GetIdpSigningCertificate(
            _configuration,
            _environment
        );
        config.SignAuthnRequest = false; // We are signing the Response/Assertion, not a request.

        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, subjectId) };
        foreach (var kvp in userClaims)
        {
            claims.Add(new Claim(kvp.Key, kvp.Value));
        }

        var saml2AuthnResponse = new Saml2AuthnResponse(config)
        {
            InResponseToAsString = context.Id,
            // Always the REGISTERED ACS URL: a URL from the request is never trusted.
            Destination = new Uri(application.SamlAcsUrl!),
            Status = Saml2StatusCodes.Success,
            ClaimsIdentity = new ClaimsIdentity(claims),
            SessionIndex = Guid.NewGuid().ToString(), // unique session id for single-logout tracking
        };

        var issuedTokenLifetime =
            application.AccessTokenLifetimeMinutes > 0
                ? application.AccessTokenLifetimeMinutes
                : 60;
        saml2AuthnResponse.CreateSecurityToken(
            appliesToAddress: application.SamlSpEntityId!,
            issuedTokenLifetime: issuedTokenLifetime
        );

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
        var baseUrlResult = ResolveIdpBaseUrl(request);
        if (baseUrlResult.IsFailure)
            throw new InvalidOperationException(baseUrlResult.Error.Message);

        var idpEntityIdResult = ResolveIdpEntityId(request);
        if (idpEntityIdResult.IsFailure)
            throw new InvalidOperationException(idpEntityIdResult.Error.Message);

        var baseUrl = baseUrlResult.Value;
        var signingCertificate = SamlCertificateHelper.GetIdpSigningCertificate(
            _configuration,
            _environment
        );

        var config = new Saml2Configuration { Issuer = idpEntityIdResult.Value };

        // Publish only the public part so external SPs can verify our assertions.
        var publicCertificate = X509CertificateLoader.LoadCertificate(signingCertificate.RawData);

        var entityDescriptor = new EntityDescriptor(config)
        {
            ValidUntil = 365,
            IdPSsoDescriptor = new IdPSsoDescriptor
            {
                WantAuthnRequestsSigned = false,
                SigningCertificates = new List<X509Certificate2> { publicCertificate },
                SingleSignOnServices = new List<SingleSignOnService>
                {
                    new()
                    {
                        Binding = ProtocolBindings.HttpRedirect,
                        Location = new Uri(baseUrl + SsoRoute),
                    },
                    new()
                    {
                        Binding = ProtocolBindings.HttpPost,
                        Location = new Uri(baseUrl + SsoRoute),
                    },
                },
                NameIDFormats = new List<Uri>
                {
                    NameIdentifierFormats.Email,
                    NameIdentifierFormats.Persistent,
                },
            },
        };

        return new Saml2Metadata(entityDescriptor).CreateMetadata().ToActionResult();
    }
}
