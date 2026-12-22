using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Security and protocol regression tests for <see cref="OidcClientService"/> (OIDC + Entra {tenantid} +
/// pure OAuth2 GitHub + redirect-URI allow-list + state ticket), <see cref="ProcessOidcCallbackCommandHandler"/>
/// (subject-swap block, verified email gate, purpose=link, hybrid MFA), and <see cref="CompleteOidcWorkspaceSelectionCommandHandler"/>.
/// </summary>
public sealed class OidcClientAndCallbackSecurityTests
{
    private static ICacheService CreateCache() =>
        new MemoryCacheService(
            new MemoryCache(new MemoryCacheOptions()),
            NullLogger<MemoryCacheService>.Instance
        );

    private static ILocalizer CreateLocalizer()
    {
        var loc = Substitute.For<ILocalizer>();
        loc[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        loc[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        return loc;
    }

    private static IIdEncryptionService CreateIdEncryption()
    {
        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc
            .TryDecrypt(Arg.Any<string>())
            .Returns(ci => Guid.TryParse(ci.ArgAt<string>(0), out var g) ? g : null);
        idEnc.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.ArgAt<Guid>(0).ToString("D"));
        idEnc.DecryptString(Arg.Any<string>()).Returns(ci => ci.ArgAt<string>(0));
        return idEnc;
    }

    [Fact]
    public async Task OidcClientService_EntraTemplate_ExtractsVerbatimClaims_EmailVerified_Mfa_UserInfoFallback_AndBlocksOpenRedirect()
    {
        using var rsa = RSA.Create(2048);
        var rsaKey = new RsaSecurityKey(rsa) { KeyId = "kid-1" };
        var jwk = JsonWebKeyConverter.ConvertFromRSASecurityKey(rsaKey);
        var jwksJson = JsonSerializer.Serialize(
            new
            {
                keys = new[]
                {
                    new
                    {
                        kty = jwk.Kty,
                        use = "sig",
                        kid = jwk.Kid,
                        e = jwk.E,
                        n = jwk.N,
                        alg = "RS256",
                    },
                },
            }
        );

        var tenantGuid = Guid.NewGuid().ToString("D");
        var idp = new IdentityProvider
        {
            Id = Guid.NewGuid(),
            Name = "Entra ID",
            Slug = "entra-id",
            Protocol = "oidc",
            Authority = "https://login.example.com/{tenantid}/v2.0",
            ClientId = "scripe-client",
            ClientSecretEncrypted = "", // public client: client_secret must NOT be sent
            IsActive = true,
            TrustIdpMfa = false,
        };

        var idpRepo = Substitute.For<IIdentityProviderRepository>();
        idpRepo.GetByIdAsync(idp.Id, Arg.Any<CancellationToken>()).Returns(idp);

        var cache = CreateCache();
        var stateStore = new ExternalAuthStateStore(cache);
        var redirectValidator = Substitute.For<IExternalRedirectUriValidator>();
        redirectValidator
            .IsAllowedAsync("https://admin.scripe.org/sso/callback", Arg.Any<CancellationToken>())
            .Returns(true);
        redirectValidator
            .IsAllowedAsync("https://evil.example/steal", Arg.Any<CancellationToken>())
            .Returns(false);

        string? capturedTokenBody = null;
        string? nonceToSign = null;
        var handler = new StubHttpHandler(async req =>
        {
            var url = req.RequestUri!.ToString();
            if (url == "https://login.example.com/common/v2.0/.well-known/openid-configuration")
            {
                return JsonResponse(
                    new
                    {
                        issuer = "https://login.example.com/{tenantid}/v2.0",
                        authorization_endpoint = "https://login.example.com/common/oauth2/v2.0/authorize",
                        token_endpoint = "https://login.example.com/common/oauth2/v2.0/token",
                        userinfo_endpoint = "https://graph.example.com/oidc/userinfo",
                        jwks_uri = "https://login.example.com/common/discovery/v2.0/keys",
                    }
                );
            }

            if (url == "https://login.example.com/common/discovery/v2.0/keys")
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(jwksJson, Encoding.UTF8, "application/json"),
                };

            if (url == "https://login.example.com/common/oauth2/v2.0/token")
            {
                capturedTokenBody = await req.Content!.ReadAsStringAsync();
                var jwt = new JsonWebTokenHandler().CreateToken(
                    new SecurityTokenDescriptor
                    {
                        Issuer = $"https://login.example.com/{tenantGuid}/v2.0",
                        Audience = "scripe-client",
                        Expires = DateTime.UtcNow.AddMinutes(10),
                        NotBefore = DateTime.UtcNow.AddMinutes(-1),
                        SigningCredentials = new SigningCredentials(
                            rsaKey,
                            SecurityAlgorithms.RsaSha256
                        ),
                        Claims = new Dictionary<string, object>
                        {
                            ["sub"] = "entra-sub-42",
                            ["tid"] = tenantGuid,
                            ["nonce"] = nonceToSign!,
                            ["xms_edov"] = "true",
                            ["amr"] = new[] { "pwd", "mfa" },
                        },
                    }
                );
                // Intentionally omit access_token? First let's omit email in id_token and provide access_token to test UserInfo fallback,
                // and also verify a second flow where access_token is absent does not throw KeyNotFoundException.
                return JsonResponse(new { id_token = jwt, access_token = "at-123" });
            }

            if (url == "https://graph.example.com/oidc/userinfo")
                return JsonResponse(
                    new
                    {
                        sub = "entra-sub-42",
                        email = "user@acme.org",
                        name = "Entra User",
                    }
                );

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var svc = new OidcClientService(
            idpRepo,
            new HttpClient(handler),
            CreateIdEncryption(),
            stateStore,
            redirectValidator,
            NullLogger<OidcClientService>.Instance
        );

        // Open redirect must be rejected.
        var openRedirect = () => svc.CreateChallengeAsync(idp.Id, "https://evil.example/steal");
        await openRedirect.Should().ThrowAsync<InvalidOperationException>();

        var challenge = await svc.CreateChallengeAsync(
            idp.Id,
            "https://admin.scripe.org/sso/callback"
        );
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(
            new Uri(challenge.AuthorizationUrl).Query
        );
        nonceToSign = query["nonce"].ToString();
        nonceToSign.Should().NotBeNullOrEmpty();

        var info = await svc.HandleCallbackAsync(
            idp.Id,
            "code-1",
            challenge.State,
            "https://admin.scripe.org/sso/callback"
        );
        info.Subject.Should().Be("entra-sub-42");
        info.Email.Should().Be("user@acme.org");
        info.EmailVerified.Should().BeTrue();
        info.MfaSatisfied.Should().BeTrue();
        capturedTokenBody.Should().NotContain("client_secret");

        // Replay of the state handle must be rejected.
        var replay = () =>
            svc.HandleCallbackAsync(
                idp.Id,
                "code-1",
                challenge.State,
                "https://admin.scripe.org/sso/callback"
            );
        await replay.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task OidcClientService_PureOAuth2GitHub_UsesVerifiedPrimaryEmailOnly()
    {
        var idp = new IdentityProvider
        {
            Id = Guid.NewGuid(),
            Name = "GitHub",
            Slug = "github",
            Protocol = "oauth2",
            AuthorizationEndpoint = "https://github.com/login/oauth/authorize",
            TokenEndpoint = "https://github.com/login/oauth/access_token",
            UserInformationEndpoint = "https://api.github.com/user",
            ClientId = "gh-id",
            ClientSecretEncrypted = "gh-secret",
            IsActive = true,
        };

        var idpRepo = Substitute.For<IIdentityProviderRepository>();
        idpRepo.GetByIdAsync(idp.Id, Arg.Any<CancellationToken>()).Returns(idp);
        var redirectValidator = Substitute.For<IExternalRedirectUriValidator>();
        redirectValidator
            .IsAllowedAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var httpHandler = new StubHttpHandler(req =>
        {
            var url = req.RequestUri!.ToString();
            if (url == "https://github.com/login/oauth/access_token")
                return Task.FromResult(JsonResponse(new { access_token = "gho_abc" })); // no id_token
            if (url == "https://api.github.com/user")
                return Task.FromResult(
                    JsonResponse(
                        new
                        {
                            id = 98765,
                            login = "octocat",
                            name = "The Octocat",
                            email = "spoofed@unverified.example",
                        }
                    )
                );
            if (url == "https://api.github.com/user/emails")
            {
                return Task.FromResult(
                    JsonResponse(
                        new[]
                        {
                            new
                            {
                                email = "spoofed@unverified.example",
                                primary = false,
                                verified = false,
                            },
                            new
                            {
                                email = "verified-primary@acme.org",
                                primary = true,
                                verified = true,
                            },
                        }
                    )
                );
            }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        });

        var svc = new OidcClientService(
            idpRepo,
            new HttpClient(httpHandler),
            CreateIdEncryption(),
            new ExternalAuthStateStore(CreateCache()),
            redirectValidator,
            NullLogger<OidcClientService>.Instance
        );

        var challenge = await svc.CreateChallengeAsync(
            idp.Id,
            "http://localhost:3000/sso/callback"
        );
        var info = await svc.HandleCallbackAsync(
            idp.Id,
            "gh-code",
            challenge.State,
            "http://localhost:3000/sso/callback"
        );

        info.Subject.Should().Be("98765");
        info.Email.Should().Be("verified-primary@acme.org");
        info.EmailVerified.Should().BeTrue();
        info.MfaSatisfied.Should().BeFalse();
    }

    [Fact]
    public async Task ProcessOidcCallback_EnforcesVerifiedEmail_SubjectSwapProtection_LinkPurpose_AndHybridMfa()
    {
        var idpId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "alice",
            Email = "alice@acme.org",
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
            Tenant = new Tenant
            {
                Id = tenantId,
                Code = "acme",
                Name = "Acme",
            },
        };

        var oidc = Substitute.For<IOidcClientService>();
        var extRepo = Substitute.For<IExternalLoginRepository>();
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .GetByEmailAsync("alice@acme.org", tenantId, Arg.Any<CancellationToken>())
            .Returns(admin);
        adminRepo.GetByIdIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        var cache = CreateCache();
        var pendingTickets = new TwoFactorPendingTicketService(cache);
        var jwt = Substitute.For<IJwtService>();
        jwt.GenerateAdminToken(adminId, "alice", tenantId, Arg.Any<string?>(), false)
            .Returns("jwt-ok");
        jwt.GenerateRefreshToken().Returns("ref-ok");

        var sec = Substitute.For<IAdminSecurityService>();
        sec.ExtractTokenData(admin)
            .Returns(
                new TokenGenerationModel(
                    ["Admin"],
                    [],
                    tenantId,
                    null,
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    false
                )
            );

        var sessionSvc = new ExternalAdminSessionService(
            adminRepo,
            Substitute.For<IRefreshTokenRepository>(),
            jwt,
            sec,
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<ISubscriptionStatusProvider>(),
            pendingTickets,
            CreateLocalizer()
        );

        var handler = new ProcessOidcCallbackCommandHandler(
            oidc,
            extRepo,
            adminRepo,
            Substitute.For<ICustomerAccountRepository>(),
            Substitute.For<IRefreshTokenRepository>(),
            jwt,
            sessionSvc,
            Substitute.For<IIdentityUnitOfWork>(),
            CreateIdEncryption(),
            cache,
            CreateLocalizer(),
            Substitute.For<ITenantDomainRepository>()
        );

        // 1. Unverified email must NOT auto-link.
        oidc.HandleCallbackAsync(idpId, "c1", "s1", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(
                new OidcUserInfo
                {
                    Subject = "sub-1",
                    Email = "alice@acme.org",
                    EmailVerified = false,
                    ProviderName = "okta",
                    IdentityProviderId = idpId,
                    TenantId = tenantId,
                }
            );
        var unverified = await handler.Handle(
            new ProcessOidcCallbackCommand(
                idpId.ToString("D"),
                "c1",
                null,
                "s1",
                "http://localhost:3000/cb",
                null
            ),
            CancellationToken.None
        );
        unverified.IsSuccess.Should().BeTrue();
        unverified.Value.NoLinkedAccount.Should().BeTrue();

        // 2. Subject-swap blocked when admin already has a different ProviderKey for this provider.
        extRepo
            .GetByAdminAndIdentityProviderAsync(
                adminId,
                idpId,
                "okta",
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new ExternalLogin
                {
                    Id = Guid.NewGuid(),
                    UserId = adminId,
                    IdentityProviderId = idpId,
                    ProviderName = "okta",
                    ProviderKey = "sub-original",
                }
            );
        oidc.HandleCallbackAsync(idpId, "c2", "s2", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(
                new OidcUserInfo
                {
                    Subject = "sub-attacker",
                    Email = "alice@acme.org",
                    EmailVerified = true,
                    ProviderName = "okta",
                    IdentityProviderId = idpId,
                    TenantId = tenantId,
                }
            );
        var swap = await handler.Handle(
            new ProcessOidcCallbackCommand(
                idpId.ToString("D"),
                "c2",
                null,
                "s2",
                "http://localhost:3000/cb",
                null
            ),
            CancellationToken.None
        );
        swap.IsSuccess.Should().BeFalse();

        // 3. Untrusted IdP without AMR MFA => Requires2FA + TwoFactorPendingToken (NO tokens).
        extRepo
            .ListByIdentityProviderAndKeyAsync(idpId, "sub-original", Arg.Any<CancellationToken>())
            .Returns([
                new ExternalLogin
                {
                    Id = Guid.NewGuid(),
                    UserId = adminId,
                    IdentityProviderId = idpId,
                    ProviderName = "okta",
                    ProviderKey = "sub-original",
                },
            ]);
        adminRepo
            .GetByIdsWithTenantAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([admin]);
        oidc.HandleCallbackAsync(idpId, "c3", "s3", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(
                new OidcUserInfo
                {
                    Subject = "sub-original",
                    Email = "alice@acme.org",
                    EmailVerified = true,
                    TrustIdpMfa = false,
                    MfaSatisfied = false,
                    ProviderName = "okta",
                    IdentityProviderId = idpId,
                    TenantId = tenantId,
                }
            );
        var untrusted = await handler.Handle(
            new ProcessOidcCallbackCommand(
                idpId.ToString("D"),
                "c3",
                null,
                "s3",
                "http://localhost:3000/cb",
                null
            ),
            CancellationToken.None
        );
        untrusted.IsSuccess.Should().BeTrue();
        untrusted.Value.Requires2FA.Should().BeTrue();
        untrusted.Value.TwoFactorPendingToken.Should().NotBeNullOrEmpty();
        untrusted.Value.AccessToken.Should().BeNull();

        // 4. Trusted IdP (or AMR MFA) skips SCRIPE 2FA and issues JWT.
        oidc.HandleCallbackAsync(idpId, "c4", "s4", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(
                new OidcUserInfo
                {
                    Subject = "sub-original",
                    Email = "alice@acme.org",
                    EmailVerified = true,
                    TrustIdpMfa = true,
                    ProviderName = "okta",
                    IdentityProviderId = idpId,
                    TenantId = tenantId,
                }
            );
        var trusted = await handler.Handle(
            new ProcessOidcCallbackCommand(
                idpId.ToString("D"),
                "c4",
                null,
                "s4",
                "http://localhost:3000/cb",
                null
            ),
            CancellationToken.None
        );
        trusted.IsSuccess.Should().BeTrue();
        trusted.Value.Requires2FA.Should().BeFalse();
        trusted.Value.AccessToken.Should().Be("jwt-ok");

        // 5. purpose=link creates link on ticket.LinkAdminId with NO tokens issued.
        extRepo
            .GetByAdminAndIdentityProviderAsync(
                adminId,
                idpId,
                "okta",
                Arg.Any<CancellationToken>()
            )
            .Returns((ExternalLogin?)null);
        oidc.HandleCallbackAsync(idpId, "c5", "s5", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(
                new OidcUserInfo
                {
                    Subject = "sub-linked",
                    Email = "alice@acme.org",
                    ProviderName = "okta",
                    IdentityProviderId = idpId,
                    TenantId = tenantId,
                    Purpose = ExternalAuthPurposes.Link,
                    LinkAdminId = adminId,
                    LinkTenantId = tenantId,
                }
            );
        var link = await handler.Handle(
            new ProcessOidcCallbackCommand(
                idpId.ToString("D"),
                "c5",
                null,
                "s5",
                "http://localhost:3000/cb",
                null
            ),
            CancellationToken.None
        );
        link.IsSuccess.Should().BeTrue();
        link.Value.Linked.Should().BeTrue();
        link.Value.AccessToken.Should().BeNull();
    }

    [Fact]
    public async Task CompleteOidcWorkspaceSelection_RejectsCorruptNonEmptyTenantId_With422()
    {
        var cache = CreateCache();
        await cache.SetAsync(
            $"auth:ext-ws-select:{ExternalAuthTokenHash.Hash("tok-1")}",
            new SsoTempLoginData
            {
                Email = "a@b.c",
                ProviderName = "okta",
                ProviderKey = "sub-1",
                ProviderId = Guid.NewGuid().ToString("D"),
                IdentityProviderId = Guid.NewGuid(),
                AdminIds = [Guid.NewGuid()],
            }
        );

        var handler = new CompleteOidcWorkspaceSelectionCommandHandler(
            cache,
            CreateIdEncryption(),
            Substitute.For<IUserRepository>(),
            Substitute.For<IExternalLoginRepository>(),
            Substitute.For<IExternalAdminSessionService>(),
            CreateLocalizer()
        );

        var res = await handler.Handle(
            new CompleteOidcWorkspaceSelectionCommand("tok-1", "not-valid-encrypted-id", null),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeFalse();
        res.Error.Type.Should().Be(ErrorType.Validation);
    }

    [Fact]
    public void SecurityCertificateLoader_FailsClosedInProduction_AndFallsBackInDevelopment()
    {
        var emptyConfig = new ConfigurationBuilder().Build();
        var prodEnv = Substitute.For<IHostEnvironment>();
        prodEnv.EnvironmentName.Returns(Environments.Production);
        var devEnv = Substitute.For<IHostEnvironment>();
        devEnv.EnvironmentName.Returns(Environments.Development);

        var prodAct = () =>
            SecurityCertificateLoader.GetSamlSigningCertificate(emptyConfig, prodEnv);
        prodAct
            .Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*Security:SigningCertificatePfxBase64*");

        SecurityCertificateLoader
            .GetSamlSigningCertificate(emptyConfig, devEnv)
            .HasPrivateKey.Should()
            .BeTrue();

        using var cert = SecurityCertificateLoader.CreateSelfSigned("CN=Test-Persistent");
        var pfxB64 = Convert.ToBase64String(
            cert.Export(System.Security.Cryptography.X509Certificates.X509ContentType.Pfx, "pw")
        );
        var prodConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    [SecurityCertificateLoader.SigningPfxKey] = pfxB64,
                    [SecurityCertificateLoader.SigningPasswordKey] = "pw",
                }
            )
            .Build();
        SecurityCertificateLoader
            .GetSamlSigningCertificate(prodConfig, prodEnv)
            .Thumbprint.Should()
            .Be(cert.Thumbprint);
    }

    [Fact]
    public async Task ExternalRedirectUriValidator_AllowsTenantAndDevLocalhost_BlocksOpenRedirects()
    {
        var devEnv = Substitute.For<IHostEnvironment>();
        devEnv.EnvironmentName.Returns(Environments.Development);
        var prodEnv = Substitute.For<IHostEnvironment>();
        prodEnv.EnvironmentName.Returns(Environments.Production);
        var domainRepo = Substitute.For<ITenantDomainRepository>();
        var tenancy = Microsoft.Extensions.Options.Options.Create(
            new TenancySettings
            {
                PlatformDomain = "admin.scripe.org",
                FrontendBaseUrl = "https://admin.scripe.org",
            }
        );

        var devVal = new ExternalRedirectUriValidator(
            tenancy,
            new ConfigurationBuilder().Build(),
            devEnv,
            domainRepo,
            new HttpContextAccessor()
        );
        (await devVal.IsAllowedAsync("http://acme.localhost:3000/sso/callback")).Should().BeTrue();
        (await devVal.IsAllowedAsync("http://evil.com/steal")).Should().BeFalse();

        var prodVal = new ExternalRedirectUriValidator(
            tenancy,
            new ConfigurationBuilder().Build(),
            prodEnv,
            domainRepo,
            new HttpContextAccessor()
        );
        (await prodVal.IsAllowedAsync("https://acme.admin.scripe.org/sso/callback"))
            .Should()
            .BeTrue();
        (await prodVal.IsAllowedAsync("http://acme.admin.scripe.org/sso/callback"))
            .Should()
            .BeFalse();
        (await prodVal.IsAllowedAsync("https://user@admin.scripe.org/")).Should().BeFalse();
        (await prodVal.IsAllowedAsync("https://admin.scripe.org.evil.com/")).Should().BeFalse();
    }

    private static HttpResponseMessage JsonResponse(object payload) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(payload),
                Encoding.UTF8,
                "application/json"
            ),
        };

    private sealed class StubHttpHandler(
        Func<HttpRequestMessage, Task<HttpResponseMessage>> respond
    ) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken ct
        ) => respond(request);
    }
}
