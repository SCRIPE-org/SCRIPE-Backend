using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Isolation and initiation-policy tests proving global (<c>TenantId == null</c>) and
/// tenant-specific (<c>TenantId != null</c>) identity providers reject cross-tenant targets,
/// <c>custom</c>-mode tenants, slug shadowing, expired certificates, and raw/corrupt tenant IDs.
/// </summary>
public sealed class IdentityProviderIsolationAndPolicyTests
{
    private static ICacheService CreateCache() =>
        new MemoryCacheService(
            new MemoryCache(new MemoryCacheOptions()),
            NullLogger<MemoryCacheService>.Instance
        );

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

    private static string CreateSelfSignedPem(DateTimeOffset notBefore, DateTimeOffset notAfter)
    {
        using var rsa = RSA.Create(2048);
        var req = new CertificateRequest(
            "CN=test-idp.example",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1
        );
        using var cert = req.CreateSelfSigned(notBefore, notAfter);
        return cert.ExportCertificatePem();
    }

    [Fact]
    public async Task OidcChallengeAndSamlLogin_EnforceCustomMode_SlugShadowing_CrossTenant_AndStrictEncryptedIds()
    {
        var tenantA = new Tenant
        {
            Id = Guid.NewGuid(),
            Code = "FALCON",
            Name = "Desert Falcons",
            IsActive = true,
            Settings = new TenantSettings { IdentityProviderMode = "custom" },
        };
        var tenantB = new Tenant
        {
            Id = Guid.NewGuid(),
            Code = "AHLY",
            Name = "Al-Ahly",
            IsActive = true,
            Settings = new TenantSettings { IdentityProviderMode = "inherit" },
        };

        var globalGoogle = new IdentityProvider
        {
            Id = Guid.NewGuid(),
            Name = "Google",
            Slug = "google",
            Protocol = "oidc",
            Authority = "https://accounts.google.com",
            AuthorizationEndpoint = "https://accounts.google.com/o/oauth2/v2/auth",
            TokenEndpoint = "https://oauth2.googleapis.com/token",
            ClientId = "global-cid",
            IsActive = true,
            EnabledForOperationalUsers = true,
            EnabledForCustomerAccounts = true,
            TenantId = null,
        };
        var tenantBOkta = new IdentityProvider
        {
            Id = Guid.NewGuid(),
            Name = "Ahly Okta",
            Slug = "ahly-okta",
            Protocol = "oidc",
            AuthorizationEndpoint = "https://ahly.okta.com/authorize",
            TokenEndpoint = "https://ahly.okta.com/token",
            ClientId = "ahly-cid",
            IsActive = true,
            EnabledForOperationalUsers = true,
            EnabledForCustomerAccounts = true,
            TenantId = tenantB.Id,
        };
        var globalSaml = new IdentityProvider
        {
            Id = Guid.NewGuid(),
            Name = "Global SAML",
            Slug = "global-saml",
            Protocol = "saml",
            SamlIdpEntityId = "https://idp.global.example/entity",
            SamlSsoUrl = "https://idp.global.example/sso",
            SamlCertificate = CreateSelfSignedPem(
                DateTimeOffset.UtcNow.AddDays(-1),
                DateTimeOffset.UtcNow.AddDays(30)
            ),
            IsActive = true,
            EnabledForOperationalUsers = true,
            TenantId = null,
        };

        var idpRepo = Substitute.For<IIdentityProviderRepository>();
        idpRepo.GetByIdAsync(globalGoogle.Id, Arg.Any<CancellationToken>()).Returns(globalGoogle);
        idpRepo.GetByIdAsync(tenantBOkta.Id, Arg.Any<CancellationToken>()).Returns(tenantBOkta);
        idpRepo.GetByIdAsync(globalSaml.Id, Arg.Any<CancellationToken>()).Returns(globalSaml);
        idpRepo
            .GetBySlugAsync("google", tenantB.Id, Arg.Any<CancellationToken>())
            .Returns(
                new IdentityProvider
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantB.Id,
                    Slug = "google",
                }
            );

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdWithSettingsAsync(tenantA.Id, Arg.Any<CancellationToken>())
            .Returns(tenantA);
        tenantRepo
            .GetByIdWithSettingsAsync(tenantB.Id, Arg.Any<CancellationToken>())
            .Returns(tenantB);
        tenantRepo.GetByCodeAsync("FALCON", Arg.Any<CancellationToken>()).Returns(tenantA);
        tenantRepo.GetByCodeAsync("AHLY", Arg.Any<CancellationToken>()).Returns(tenantB);

        var idEnc = CreateStrictIdEncryption();
        var encFalcon = idEnc.Encrypt(tenantA.Id);
        var encAhly = idEnc.Encrypt(tenantB.Id);

        var redirectValidator = Substitute.For<IExternalRedirectUriValidator>();
        redirectValidator
            .IsAllowedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        var stateStore = new ExternalAuthStateStore(CreateCache());

        var oidcService = new OidcClientService(
            idpRepo,
            new HttpClient(),
            idEnc,
            stateStore,
            redirectValidator,
            NullLogger<OidcClientService>.Instance,
            tenantRepository: tenantRepo
        );

        await FluentActions
            .Invoking(() =>
                oidcService.CreateChallengeWithContextAsync(
                    globalGoogle.Id,
                    "https://auth.scripe.org/cb",
                    new ExternalLoginInitiationContext(TargetTenantId: tenantA.Id.ToString("D"))
                )
            )
            .Should()
            .ThrowAsync<InvalidOperationException>();

        await FluentActions
            .Invoking(() =>
                oidcService.CreateChallengeWithContextAsync(
                    globalGoogle.Id,
                    "https://auth.scripe.org/cb",
                    new ExternalLoginInitiationContext(TargetTenantId: encFalcon)
                )
            )
            .Should()
            .ThrowAsync<InvalidOperationException>();

        await FluentActions
            .Invoking(() =>
                oidcService.CreateChallengeWithContextAsync(
                    globalGoogle.Id,
                    "https://auth.scripe.org/cb",
                    new ExternalLoginInitiationContext(TargetTenantCode: "FALCON")
                )
            )
            .Should()
            .ThrowAsync<InvalidOperationException>();

        await FluentActions
            .Invoking(() =>
                oidcService.CreateChallengeWithContextAsync(
                    globalGoogle.Id,
                    "https://auth.scripe.org/cb",
                    new ExternalLoginInitiationContext(TargetTenantId: encAhly)
                )
            )
            .Should()
            .ThrowAsync<InvalidOperationException>();

        await FluentActions
            .Invoking(() =>
                oidcService.CreateChallengeWithContextAsync(
                    tenantBOkta.Id,
                    "https://auth.scripe.org/cb",
                    new ExternalLoginInitiationContext(TargetTenantCode: "FALCON")
                )
            )
            .Should()
            .ThrowAsync<InvalidOperationException>();

        var httpAccessor = Substitute.For<IHttpContextAccessor>();
        httpAccessor.HttpContext.Returns(new DefaultHttpContext());
        var urlResolver = Substitute.For<ITenantUrlResolver>();
        urlResolver.GetPlatformUrl(Arg.Any<string>()).Returns("https://auth.scripe.org");
        var samlService = new SamlClientService(
            httpAccessor,
            idEnc,
            idpRepo,
            stateStore,
            redirectValidator,
            urlResolver,
            new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Saml:SpBaseUrl"] = "https://api.scripe.org",
                    }
                )
                .Build(),
            NullLogger<SamlClientService>.Instance,
            tenantRepository: tenantRepo
        );

        var samlBlocked = await samlService.CreateLoginRequestUrlWithContextAsync(
            globalSaml.Id,
            context: new ExternalLoginInitiationContext(TargetTenantId: encFalcon)
        );
        samlBlocked.IsFailure.Should().BeTrue();
        samlBlocked.Error.Code.Should().Be(ErrorCodes.Forbidden);

        globalSaml.SamlCertificate = CreateSelfSignedPem(
            DateTimeOffset.UtcNow.AddDays(-60),
            DateTimeOffset.UtcNow.AddDays(-1)
        );
        var expiredResult = await samlService.CreateLoginRequestUrlAsync(globalSaml.Id);
        expiredResult.IsFailure.Should().BeTrue();
        expiredResult.Error.Code.Should().Be("saml_certificate_expired");
    }
}
