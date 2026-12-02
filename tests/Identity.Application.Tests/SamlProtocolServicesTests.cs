using System.Security.Claims;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using ITfoxtec.Identity.Saml2;
using ITfoxtec.Identity.Saml2.Schemas;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Primitives;
using NSubstitute;

namespace Identity.Application.Tests;

/// <summary>
/// Protocol-level tests for <see cref="SamlCertificateHelper"/>, <see cref="SamlClientService"/> and
/// <see cref="SamlServerService"/> using real X.509 certificates and ITfoxtec SAML2 XML payloads.
/// </summary>
public sealed class SamlProtocolServicesTests
{
    private const string SpHost = "api.scripe.test";
    private const string SpEntityId = "https://api.scripe.test";
    private const string IdpEntityId = "https://idp.corp.test/metadata";
    private const string IdpSsoUrl = "https://idp.corp.test/sso";
    private const string EncryptedProviderId = "enc-provider-1";

    private static readonly X509Certificate2 IdpCert = SecurityCertificateLoader.CreateSelfSigned(
        "CN=Test SAML IdP"
    );
    private static readonly X509Certificate2 OtherCert = SecurityCertificateLoader.CreateSelfSigned(
        "CN=Untrusted SAML IdP"
    );

    private static string IdpCertPem()
    {
        var base64 = Convert.ToBase64String(
            IdpCert.RawData,
            Base64FormattingOptions.InsertLineBreaks
        );
        return $"-----BEGIN CERTIFICATE-----\r\n{base64}\r\n-----END CERTIFICATE-----\r\n";
    }

    private static string ExportPfxBase64(X509Certificate2 cert, string password) =>
        Convert.ToBase64String(cert.Export(X509ContentType.Pfx, password));

    private static IConfiguration BuildConfig(Dictionary<string, string?>? values = null)
    {
        var merged = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["Saml:SpBaseUrl"] = $"https://{SpHost}",
            ["Saml:IdpEntityId"] = $"https://{SpHost}/api/v1/auth/saml/metadata",
        };
        if (values is not null)
        {
            foreach (var (key, value) in values)
                merged[key] = value;
        }
        return new ConfigurationBuilder().AddInMemoryCollection(merged).Build();
    }

    private static IHostEnvironment BuildEnv(string environmentName)
    {
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(environmentName);
        return env;
    }

    private static DefaultHttpContext BuildHttpContext(string method = "GET")
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Scheme = "https";
        ctx.Request.Host = new HostString(SpHost);
        ctx.Request.Method = method;
        return ctx;
    }

    private static IdentityProvider BuildSamlProvider(Guid? tenantId = null, string? cert = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            Name = "Corp SAML",
            Slug = "corp-saml",
            Protocol = "saml",
            IsActive = true,
            TenantId = tenantId,
            SamlIdpEntityId = IdpEntityId,
            SamlSsoUrl = IdpSsoUrl,
            SamlCertificate = cert ?? IdpCertPem(),
        };

    private static (
        SamlClientService Service,
        IIdentityProviderRepository IdpRepo,
        IExternalAuthStateStore StateStore,
        IExternalRedirectUriValidator RedirectValidator,
        ITenantUrlResolver UrlResolver
    ) CreateClientService(IConfiguration? config = null, DefaultHttpContext? httpContext = null)
    {
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(httpContext ?? BuildHttpContext());

        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.Encrypt(Arg.Any<Guid>()).Returns(EncryptedProviderId);

        var idpRepo = Substitute.For<IIdentityProviderRepository>();
        var stateStore = Substitute.For<IExternalAuthStateStore>();
        var redirectValidator = Substitute.For<IExternalRedirectUriValidator>();
        var urlResolver = Substitute.For<ITenantUrlResolver>();
        urlResolver.GetPlatformUrl(Arg.Any<string>()).Returns("https://app.scripe.test");
        urlResolver
            .GetFrontendBaseUrlAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns("https://acme.scripe.test");

        var service = new SamlClientService(
            accessor,
            encryption,
            idpRepo,
            stateStore,
            redirectValidator,
            urlResolver,
            config ?? BuildConfig(),
            NullLogger<SamlClientService>.Instance
        );

        return (service, idpRepo, stateStore, redirectValidator, urlResolver);
    }

    private static HttpRequest BuildSignedAssertionPostRequest(
        X509Certificate2 signingCert,
        string inResponseTo,
        string audience,
        string relayState,
        string authnContextClassRef,
        string subject = "alice@corp.test",
        string? issuer = null
    )
    {
        var idpConfig = new Saml2Configuration
        {
            Issuer = issuer ?? IdpEntityId,
            SingleSignOnDestination = new Uri(
                $"{SpEntityId}/api/v1/auth/saml/acs/{EncryptedProviderId}"
            ),
            SigningCertificate = signingCert,
            SignAuthnRequest = false,
            CertificateValidationMode = System
                .ServiceModel
                .Security
                .X509CertificateValidationMode
                .None,
            RevocationMode = X509RevocationMode.NoCheck,
        };

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, subject),
            new(ClaimTypes.Email, subject),
            new(ClaimTypes.Name, "Alice"),
        };

        var response = new Saml2AuthnResponse(idpConfig)
        {
            InResponseToAsString = inResponseTo,
            Destination = new Uri($"{SpEntityId}/api/v1/auth/saml/acs/{EncryptedProviderId}"),
            Status = Saml2StatusCodes.Success,
            ClaimsIdentity = new ClaimsIdentity(claims),
            SessionIndex = Guid.NewGuid().ToString(),
        };
        response.CreateSecurityToken(audience, authnContext: new Uri(authnContextClassRef));

        var binding = new Saml2PostBinding { RelayState = relayState };
        binding.Bind(response);

        var samlResponseValue = ExtractHiddenInput(binding.PostContent, "SAMLResponse");

        var ctx = BuildHttpContext("POST");
        ctx.Request.ContentType = "application/x-www-form-urlencoded";
        ctx.Request.Form = new FormCollection(
            new Dictionary<string, StringValues>
            {
                ["SAMLResponse"] = samlResponseValue,
                ["RelayState"] = relayState,
            }
        );
        return ctx.Request;
    }

    private static string ExtractHiddenInput(string html, string name)
    {
        var match = Regex.Match(
            html,
            $@"name=""{Regex.Escape(name)}""\s+value=""([^""]+)""",
            RegexOptions.IgnoreCase
        );
        match.Success.Should().BeTrue();
        return System.Net.WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    // ── SamlCertificateHelper ──────────────────────────────────────────────

    [Fact]
    public void TryLoadPublicCertificate_StripsPemHeadersAndWhitespace()
    {
        var pem = "  " + IdpCertPem() + "  ";
        var ok = SamlCertificateHelper.TryLoadPublicCertificate(pem, out var cert);

        ok.Should().BeTrue();
        cert.Should().NotBeNull();
        cert!.Thumbprint.Should().Be(IdpCert.Thumbprint);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \r\n\t  ")]
    [InlineData("-----BEGIN CERTIFICATE-----\nnot-valid-base64!!!\n-----END CERTIFICATE-----")]
    [InlineData("AQIDBA==")] // valid Base64, invalid X.509 DER
    public void TryLoadPublicCertificate_EmptyOrMalformed_ReturnsFalse(string? value)
    {
        SamlCertificateHelper.TryLoadPublicCertificate(value, out var cert).Should().BeFalse();
        cert.Should().BeNull();
    }

    // ── SamlClientService ──────────────────────────────────────────────────

    [Fact]
    public async Task CreateLoginRequestUrlAsync_EmptyCertificate_FailsClosed()
    {
        var (service, idpRepo, _, _, _) = CreateClientService();
        var provider = BuildSamlProvider(cert: "   ");
        idpRepo.GetByIdAsync(provider.Id, Arg.Any<CancellationToken>()).Returns(provider);

        var result = await service.CreateLoginRequestUrlAsync(provider.Id);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("saml_certificate_invalid");
    }

    [Fact]
    public async Task CreateLoginRequestUrlAsync_NoSpSigningCert_DoesNotSignAuthnRequest()
    {
        var (service, idpRepo, stateStore, redirectValidator, _) = CreateClientService();
        var provider = BuildSamlProvider();
        idpRepo.GetByIdAsync(provider.Id, Arg.Any<CancellationToken>()).Returns(provider);
        redirectValidator
            .IsAllowedAsync(
                "https://acme.scripe.test/sso/saml/callback",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        ExternalAuthStateTicket? savedTicket = null;
        stateStore
            .CreateAsync(
                Arg.Do<ExternalAuthStateTicket>(t => savedTicket = t),
                Arg.Any<CancellationToken>()
            )
            .Returns("relay-state-1");

        var result = await service.CreateLoginRequestUrlAsync(
            provider.Id,
            "https://acme.scripe.test/sso/saml/callback"
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().StartWith(IdpSsoUrl);
        result.Value.Should().Contain("SAMLRequest=");
        result.Value.Should().Contain("RelayState=relay-state-1");
        result.Value.Should().NotContain("Signature=");
        savedTicket.Should().NotBeNull();
        savedTicket!.Protocol.Should().Be("saml");
        savedTicket.Purpose.Should().Be(ExternalAuthPurposes.Login);
        savedTicket.ReturnOrigin.Should().Be("https://acme.scripe.test");
        string.IsNullOrEmpty(savedTicket.Nonce).Should().BeFalse();
    }

    [Fact]
    public async Task CreateLoginRequestUrlAsync_WithConfiguredSpSigningCert_SignsAuthnRequest()
    {
        var spCert = SecurityCertificateLoader.CreateSelfSigned("CN=Test SAML SP");
        var cfg = BuildConfig(
            new Dictionary<string, string?>
            {
                [SecurityCertificateLoader.SigningPfxKey] = ExportPfxBase64(spCert, "pw"),
                [SecurityCertificateLoader.SigningPasswordKey] = "pw",
            }
        );
        var (service, idpRepo, stateStore, _, _) = CreateClientService(cfg);
        var provider = BuildSamlProvider();
        idpRepo.GetByIdAsync(provider.Id, Arg.Any<CancellationToken>()).Returns(provider);
        stateStore
            .CreateAsync(Arg.Any<ExternalAuthStateTicket>(), Arg.Any<CancellationToken>())
            .Returns("relay-signed");

        var result = await service.CreateLoginRequestUrlAsync(provider.Id);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Contain("SigAlg=");
        result.Value.Should().Contain("Signature=");
    }

    [Fact]
    public async Task CreateLinkRequestUrlAsync_StoresLinkPurposeAdminAndTenantInTicket()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var (service, idpRepo, stateStore, _, _) = CreateClientService();
        var provider = BuildSamlProvider(tenantId: tenantId);
        idpRepo.GetByIdAsync(provider.Id, Arg.Any<CancellationToken>()).Returns(provider);

        ExternalAuthStateTicket? savedTicket = null;
        stateStore
            .CreateAsync(
                Arg.Do<ExternalAuthStateTicket>(t => savedTicket = t),
                Arg.Any<CancellationToken>()
            )
            .Returns("relay-link-1");

        var result = await service.CreateLinkRequestUrlAsync(provider.Id, adminId, tenantId);

        result.IsSuccess.Should().BeTrue();
        savedTicket.Should().NotBeNull();
        savedTicket!.Protocol.Should().Be("saml");
        savedTicket.Purpose.Should().Be(ExternalAuthPurposes.Link);
        savedTicket.LinkAdminId.Should().Be(adminId);
        savedTicket.LinkTenantId.Should().Be(tenantId);
        savedTicket.ReturnOrigin.Should().Be("https://acme.scripe.test");
    }

    [Fact]
    public async Task ValidateAssertionAsync_ValidSignedMfaAssertion_ReturnsMfaSatisfiedTrue()
    {
        var (service, idpRepo, stateStore, _, _) = CreateClientService();
        var provider = BuildSamlProvider();
        idpRepo.GetByIdAsync(provider.Id, Arg.Any<CancellationToken>()).Returns(provider);

        var requestId = "id-" + Guid.NewGuid().ToString("N");
        var ticket = new ExternalAuthStateTicket
        {
            Protocol = "saml",
            IdentityProviderId = provider.Id,
            Purpose = ExternalAuthPurposes.Login,
            Nonce = requestId,
            ReturnOrigin = "https://app.scripe.test",
        };
        stateStore.ConsumeAsync("relay-ok", Arg.Any<CancellationToken>()).Returns(ticket);

        var post = BuildSignedAssertionPostRequest(
            IdpCert,
            inResponseTo: requestId,
            audience: SpEntityId,
            relayState: "relay-ok",
            authnContextClassRef: "urn:oasis:names:tc:SAML:2.0:ac:classes:TimeSyncToken"
        );

        var result = await service.ValidateAssertionAsync(provider.Id, post);

        result.Succeeded.Should().BeTrue();
        result.MfaSatisfied.Should().BeTrue();
        result.Principal.Should().NotBeNull();
        result.Ticket.Should().Be(ticket);
    }

    [Fact]
    public async Task ValidateAssertionAsync_ValidSignedPasswordAssertion_ReturnsMfaSatisfiedFalse()
    {
        var (service, idpRepo, stateStore, _, _) = CreateClientService();
        var provider = BuildSamlProvider();
        idpRepo.GetByIdAsync(provider.Id, Arg.Any<CancellationToken>()).Returns(provider);

        var requestId = "id-" + Guid.NewGuid().ToString("N");
        stateStore
            .ConsumeAsync("relay-pwd", Arg.Any<CancellationToken>())
            .Returns(
                new ExternalAuthStateTicket
                {
                    Protocol = "saml",
                    IdentityProviderId = provider.Id,
                    Purpose = ExternalAuthPurposes.Login,
                    Nonce = requestId,
                    ReturnOrigin = "https://app.scripe.test",
                }
            );

        var post = BuildSignedAssertionPostRequest(
            IdpCert,
            inResponseTo: requestId,
            audience: SpEntityId,
            relayState: "relay-pwd",
            authnContextClassRef: "urn:oasis:names:tc:SAML:2.0:ac:classes:PasswordProtectedTransport"
        );

        var result = await service.ValidateAssertionAsync(provider.Id, post);

        result.Succeeded.Should().BeTrue();
        result.MfaSatisfied.Should().BeFalse();
    }

    [Fact]
    public async Task ValidateAssertionAsync_WrongSigningKey_IsRejected()
    {
        var (service, idpRepo, stateStore, _, _) = CreateClientService();
        var provider = BuildSamlProvider();
        idpRepo.GetByIdAsync(provider.Id, Arg.Any<CancellationToken>()).Returns(provider);

        var requestId = "id-" + Guid.NewGuid().ToString("N");
        stateStore
            .ConsumeAsync("relay-bad-sig", Arg.Any<CancellationToken>())
            .Returns(
                new ExternalAuthStateTicket
                {
                    Protocol = "saml",
                    IdentityProviderId = provider.Id,
                    Purpose = ExternalAuthPurposes.Login,
                    Nonce = requestId,
                }
            );

        var post = BuildSignedAssertionPostRequest(
            OtherCert,
            inResponseTo: requestId,
            audience: SpEntityId,
            relayState: "relay-bad-sig",
            authnContextClassRef: "urn:oasis:names:tc:SAML:2.0:ac:classes:PasswordProtectedTransport"
        );

        var result = await service.ValidateAssertionAsync(provider.Id, post);

        result.Succeeded.Should().BeFalse();
        result.ErrorCode.Should().Be("saml_invalid_response");
    }

    [Fact]
    public async Task ValidateAssertionAsync_WrongAudience_IsRejected()
    {
        var (service, idpRepo, stateStore, _, _) = CreateClientService();
        var provider = BuildSamlProvider();
        idpRepo.GetByIdAsync(provider.Id, Arg.Any<CancellationToken>()).Returns(provider);

        var requestId = "id-" + Guid.NewGuid().ToString("N");
        stateStore
            .ConsumeAsync("relay-bad-aud", Arg.Any<CancellationToken>())
            .Returns(
                new ExternalAuthStateTicket
                {
                    Protocol = "saml",
                    IdentityProviderId = provider.Id,
                    Purpose = ExternalAuthPurposes.Login,
                    Nonce = requestId,
                }
            );

        var post = BuildSignedAssertionPostRequest(
            IdpCert,
            inResponseTo: requestId,
            audience: "https://some-other-sp.example",
            relayState: "relay-bad-aud",
            authnContextClassRef: "urn:oasis:names:tc:SAML:2.0:ac:classes:PasswordProtectedTransport"
        );

        var result = await service.ValidateAssertionAsync(provider.Id, post);

        result.Succeeded.Should().BeFalse();
        result.ErrorCode.Should().Be("saml_invalid_response");
    }

    [Fact]
    public async Task ValidateAssertionAsync_ReplayedOrUnknownRelayState_FailsWithTenantFallbackOrigin()
    {
        var tenantId = Guid.NewGuid();
        var (service, idpRepo, stateStore, _, _) = CreateClientService();
        var provider = BuildSamlProvider(tenantId: tenantId);
        idpRepo.GetByIdAsync(provider.Id, Arg.Any<CancellationToken>()).Returns(provider);
        stateStore
            .ConsumeAsync("replayed", Arg.Any<CancellationToken>())
            .Returns((ExternalAuthStateTicket?)null);

        var ctx = BuildHttpContext("POST");
        ctx.Request.ContentType = "application/x-www-form-urlencoded";
        ctx.Request.Form = new FormCollection(
            new Dictionary<string, StringValues> { ["RelayState"] = "replayed" }
        );

        var result = await service.ValidateAssertionAsync(provider.Id, ctx.Request);

        result.Succeeded.Should().BeFalse();
        result.ErrorCode.Should().Be("saml_invalid_state");
        result.FallbackOrigin.Should().Be("https://acme.scripe.test");
    }

    // ── SamlServerService (IdP side) ───────────────────────────────────────

    [Fact]
    public void SamlServerService_GetMetadata_InProductionWithoutCert_ThrowsInvalidOperationException()
    {
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(BuildHttpContext());
        var server = new SamlServerService(
            accessor,
            BuildConfig(),
            BuildEnv("Production"),
            NullLogger<SamlServerService>.Instance
        );

        Action act = () => _ = server.GetMetadata();

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void SamlServerService_GetMetadata_InDevelopment_PublishesPublicSigningCertificate()
    {
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(BuildHttpContext());
        var server = new SamlServerService(
            accessor,
            BuildConfig(),
            BuildEnv("Development"),
            NullLogger<SamlServerService>.Instance
        );

        var result = server.GetMetadata();

        var content = result.Should().BeOfTypeAndWhich<ContentResult>().Subject;
        content.Content.Should().Contain("X509Certificate");
        content.Content.Should().Contain("/api/v1/auth/saml/sso");
    }

    [Fact]
    public async Task SamlServerService_ProcessAuthnRequestAsync_RejectsWrongAcsUrlAndEmitsSignedAssertionForValid()
    {
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(BuildHttpContext());
        var server = new SamlServerService(
            accessor,
            BuildConfig(),
            BuildEnv("Development"),
            NullLogger<SamlServerService>.Instance
        );

        var app = new OAuthApplication
        {
            Id = Guid.NewGuid(),
            DisplayName = "External SP",
            ClientId = "ext-sp",
            Protocol = "saml",
            SamlSpEntityId = "https://sp.partner.test",
            SamlAcsUrl = "https://sp.partner.test/acs",
            IsActive = true,
        };

        var ssoEndpoint = new Uri($"{SpEntityId}/api/v1/auth/saml/sso");

        // 1. Wrong ACS URL must be rejected.
        var badBinding = new Saml2RedirectBinding();
        badBinding.Bind(
            new Saml2AuthnRequest(
                new Saml2Configuration
                {
                    Issuer = app.SamlSpEntityId,
                    SingleSignOnDestination = ssoEndpoint,
                }
            )
            {
                AssertionConsumerServiceUrl = new Uri("https://evil.example/acs"),
            }
        );
        var badCtx = BuildHttpContext("GET");
        badCtx.Request.Path = "/api/v1/auth/saml/sso";
        badCtx.Request.QueryString = new QueryString(badBinding.RedirectLocation.Query);

        var badResult = await server.ProcessAuthnRequestAsync(app, badCtx.Request);
        badResult.IsSuccess.Should().BeFalse();
        badResult.Error.Code.Should().Be("SAML_ACS_MISMATCH");

        // 2. Valid AuthnRequest produces a signed SAML Response targeting the registered ACS URL.
        var goodBinding = new Saml2RedirectBinding { RelayState = "sp-state" };
        goodBinding.Bind(
            new Saml2AuthnRequest(
                new Saml2Configuration
                {
                    Issuer = app.SamlSpEntityId,
                    SingleSignOnDestination = ssoEndpoint,
                }
            )
            {
                AssertionConsumerServiceUrl = new Uri(app.SamlAcsUrl),
            }
        );
        var goodCtx = BuildHttpContext("GET");
        goodCtx.Request.Path = "/api/v1/auth/saml/sso";
        goodCtx.Request.QueryString = new QueryString(goodBinding.RedirectLocation.Query);

        var goodResult = await server.ProcessAuthnRequestAsync(app, goodCtx.Request);
        goodResult.IsSuccess.Should().BeTrue();
        goodResult.Value.RelayState.Should().Be("sp-state");

        var postResult = await server.GenerateAssertionAsync(
            app,
            goodResult.Value,
            "alice@scripe.test",
            new Dictionary<string, string> { ["email"] = "alice@scripe.test" }
        );
        var content = postResult.Should().BeOfTypeAndWhich<ContentResult>().Subject;
        content.Content.Should().Contain(app.SamlAcsUrl);
        var samlResponseB64 = ExtractHiddenInput(content.Content!, "SAMLResponse");
        var decodedXml = Encoding.UTF8.GetString(Convert.FromBase64String(samlResponseB64));
        decodedXml.Should().Contain("Signature");
        decodedXml.Should().Contain(app.SamlSpEntityId);
    }
}
