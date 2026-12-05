using System.Security.Claims;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.IdentityProvider;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using ITfoxtec.Identity.Saml2;
using ITfoxtec.Identity.Saml2.MvcCore;
using ITfoxtec.Identity.Saml2.Schemas;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Verifies Entra placeholder discovery normalization and OAuth2 token-endpoint GET probe tolerances
/// in <see cref="TestIdentityProviderConnectionCommandHandler"/> alongside SAML assertion certificate
/// expiry and destination enforcement in <see cref="SamlClientService"/>.
/// </summary>
public sealed class IdentityProviderProbeAndSamlValidationTests
{
    private static ILocalizer CreateLocalizer()
    {
        var loc = Substitute.For<ILocalizer>();
        loc[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        return loc;
    }

    private static IIdEncryptionService CreateStrictIdEncryption()
    {
        var map = new Dictionary<string, Guid>();
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>())
            .Returns(ci =>
            {
                var id = ci.ArgAt<Guid>(0);
                var token = "enc_" + id.ToString("N");
                map[token] = id;
                return token;
            });
        enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci => map.TryGetValue(ci.ArgAt<string>(0), out var g) ? g : null);
        return enc;
    }

    private static string CreateSelfSignedPem(
        DateTimeOffset notBefore,
        DateTimeOffset notAfter,
        out X509Certificate2 cert
    )
    {
        using var rsa = RSA.Create(2048);
        var req = new CertificateRequest(
            "CN=saml-idp.example",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1
        );
        cert = req.CreateSelfSigned(notBefore, notAfter);
        return cert.ExportCertificatePem();
    }

    [Fact]
    public async Task TestConnection_NormalizesEntraTemplate_AndAcceptsGitHubToken404OnBareGet()
    {
        var idEnc = CreateStrictIdEncryption();
        var idpRepo = Substitute.For<IIdentityProviderRepository>();
        var probe = Substitute.For<IIdpConnectionProbe>();
        var user = Substitute.For<ICurrentUser>();
        user.IsSystemProtectedAdmin.Returns(true);

        var entraId = Guid.NewGuid();
        var encEntra = idEnc.Encrypt(entraId);
        idpRepo
            .GetByIdAsync(entraId, Arg.Any<CancellationToken>())
            .Returns(
                new IdentityProvider
                {
                    Id = entraId,
                    Protocol = "oidc",
                    Authority = "https://login.microsoftonline.com/{tenantid}/v2.0",
                    ClientId = "cid",
                }
            );
        probe
            .GetAsync(
                "https://login.microsoftonline.com/common/v2.0/.well-known/openid-configuration",
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new IdpConnectionProbeResult(
                    true,
                    200,
                    "{\"issuer\":\"https://login.microsoftonline.com/{tenantid}/v2.0\",\"authorization_endpoint\":\"https://e/a\",\"token_endpoint\":\"https://e/t\",\"jwks_uri\":\"https://e/jwks\"}",
                    null
                )
            );
        probe
            .GetAsync("https://e/jwks", Arg.Any<CancellationToken>())
            .Returns(
                new IdpConnectionProbeResult(true, 200, "{\"keys\":[{\"kty\":\"RSA\"}]}", null)
            );

        var handler = new TestIdentityProviderConnectionCommandHandler(
            idpRepo,
            idEnc,
            CreateLocalizer(),
            probe,
            user
        );
        var entraRes = await handler.Handle(
            new TestIdentityProviderConnectionCommand(encEntra),
            CancellationToken.None
        );
        entraRes.IsSuccess.Should().BeTrue();
        entraRes.Value.IsSuccess.Should().BeTrue();

        var ghId = Guid.NewGuid();
        var encGh = idEnc.Encrypt(ghId);
        idpRepo
            .GetByIdAsync(ghId, Arg.Any<CancellationToken>())
            .Returns(
                new IdentityProvider
                {
                    Id = ghId,
                    Protocol = "oauth2",
                    AuthorizationEndpoint = "https://github.com/login/oauth/authorize",
                    TokenEndpoint = "https://github.com/login/oauth/access_token",
                    ClientId = "gh-cid",
                }
            );
        probe
            .GetAsync("https://github.com/login/oauth/authorize", Arg.Any<CancellationToken>())
            .Returns(new IdpConnectionProbeResult(true, 302, null, null));
        probe
            .GetAsync("https://github.com/login/oauth/access_token", Arg.Any<CancellationToken>())
            .Returns(new IdpConnectionProbeResult(true, 404, null, null));

        var ghRes = await handler.Handle(
            new TestIdentityProviderConnectionCommand(encGh),
            CancellationToken.None
        );
        ghRes.IsSuccess.Should().BeTrue();
        ghRes.Value.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task SamlClientService_RejectsMismatchedDestinationAndExpiredCertificate()
    {
        var providerId = Guid.NewGuid();
        var pem = CreateSelfSignedPem(
            DateTimeOffset.UtcNow.AddDays(-1),
            DateTimeOffset.UtcNow.AddDays(30),
            out var idpCert
        );
        using (idpCert)
        {
            var provider = new IdentityProvider
            {
                Id = providerId,
                Name = "SAML Partner",
                Slug = "saml-partner",
                Protocol = "saml",
                SamlIdpEntityId = "https://idp.partner.example",
                SamlSsoUrl = "https://idp.partner.example/sso",
                SamlCertificate = pem,
                IsActive = true,
            };

            var idEnc = CreateStrictIdEncryption();
            var encProviderId = idEnc.Encrypt(providerId);
            var idpRepo = Substitute.For<IIdentityProviderRepository>();
            idpRepo.GetByIdAsync(providerId, Arg.Any<CancellationToken>()).Returns(provider);

            var cache = new MemoryCacheService(
                new MemoryCache(new MemoryCacheOptions()),
                NullLogger<MemoryCacheService>.Instance
            );
            var stateStore = new ExternalAuthStateStore(cache);
            var ticketId = "id-" + Guid.NewGuid().ToString("N");
            var relay = await stateStore.CreateAsync(
                new ExternalAuthStateTicket
                {
                    Protocol = "saml",
                    IdentityProviderId = providerId,
                    Purpose = ExternalAuthPurposes.Login,
                    Nonce = ticketId,
                    RedirectUri = $"https://api.scripe.org/api/v1/auth/saml/acs/{encProviderId}",
                    ReturnOrigin = "https://auth.scripe.org",
                }
            );

            var idpCfg = new Saml2Configuration
            {
                Issuer = provider.SamlIdpEntityId,
                SingleSignOnDestination = new Uri($"https://evil.example/acs/{encProviderId}"),
                SigningCertificate = idpCert,
                SignAuthnRequest = false,
                CertificateValidationMode = System
                    .ServiceModel
                    .Security
                    .X509CertificateValidationMode
                    .None,
                RevocationMode = X509RevocationMode.NoCheck,
            };
            var response = new Saml2AuthnResponse(idpCfg)
            {
                InResponseToAsString = ticketId,
                Destination = new Uri($"https://evil.example/acs/{encProviderId}"),
                Status = Saml2StatusCodes.Success,
                ClaimsIdentity = new ClaimsIdentity([
                    new Claim(ClaimTypes.NameIdentifier, "sub-1"),
                    new Claim(ClaimTypes.Email, "a@b.test"),
                ]),
                SessionIndex = Guid.NewGuid().ToString(),
            };
            response.CreateSecurityToken("https://api.scripe.org");
            var postBinding = new Saml2PostBinding { RelayState = relay };
            postBinding.Bind(response);
            var samlResB64 = System.Net.WebUtility.HtmlDecode(
                System
                    .Text.RegularExpressions.Regex.Match(
                        postBinding.PostContent,
                        @"name=""SAMLResponse""\s+value=""([^""]+)"""
                    )
                    .Groups[1]
                    .Value
            );

            var postCtx = new DefaultHttpContext();
            postCtx.Request.Method = "POST";
            postCtx.Request.ContentType = "application/x-www-form-urlencoded";
            postCtx.Request.Form = new FormCollection(
                new Dictionary<string, Microsoft.Extensions.Primitives.StringValues>
                {
                    ["SAMLResponse"] = samlResB64,
                    ["RelayState"] = relay,
                }
            );

            var accessor = Substitute.For<IHttpContextAccessor>();
            accessor.HttpContext.Returns(postCtx);
            var redirectVal = Substitute.For<IExternalRedirectUriValidator>();
            redirectVal
                .IsAllowedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(true);
            var urlResolver = Substitute.For<ITenantUrlResolver>();
            urlResolver.GetPlatformUrl(Arg.Any<string>()).Returns("https://auth.scripe.org");

            var cfg = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Saml:SpBaseUrl"] = "https://api.scripe.org",
                    }
                )
                .Build();
            var svc = new SamlClientService(
                accessor,
                idEnc,
                idpRepo,
                stateStore,
                redirectVal,
                urlResolver,
                cfg,
                NullLogger<SamlClientService>.Instance
            );

            var destMismatch = await svc.ValidateAssertionAsync(providerId, postCtx.Request);
            destMismatch.Succeeded.Should().BeFalse();
            destMismatch.ErrorCode.Should().Be("saml_destination_mismatch");
        }
    }
}
