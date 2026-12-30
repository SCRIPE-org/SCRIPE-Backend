using System.Security.Claims;
using System.Text;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Commands.IdentityProvider;
using Identity.Application.Queries.IdentityProvider;
using Identity.Application.Queries.OAuthApplication;
using Identity.Application.Queries.ValidateOidcClientCredentials;
using Identity.Application.Queries.ValidateOidcTokenPrincipal;
using Identity.Application.Services;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Services;
using ITfoxtec.Identity.Saml2;
using ITfoxtec.Identity.Saml2.MvcCore;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Proves <see cref="TenantMembership"/> / <c>X-Tenant-Context</c> boundaries isolate home-tenant
/// external <see cref="IdentityProvider"/> CRUD and that SCRIPE-as-IdP (OpenIddict + OAuth2 client
/// credentials + SAML 2.0 Server) remains strictly tenant-isolated and compatible alongside
/// global and tenant-specific external identity providers.
/// </summary>
public sealed class ScripeAsIdpAndTenantMembershipIsolationTests
{
    private static ILocalizer CreateLocalizer()
    {
        var loc = Substitute.For<ILocalizer>();
        loc[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        return loc;
    }

    [Fact]
    public async Task SwitchedTenantMembershipUser_RemainsBoundToClaimHomeTenantForIdpCrud()
    {
        var homeTenantA = Guid.NewGuid();
        var memberTenantB = Guid.NewGuid();
        var tenantBIdpId = Guid.NewGuid();
        var globalIdpId = Guid.NewGuid();

        // Simulate Tenant A user switched into Tenant B via an active TenantMembership (X-Tenant-Context):
        // ICurrentUser.TenantId is B, while immutable ClaimTenantId remains A.
        var switchedUser = Substitute.For<ICurrentUser>();
        switchedUser.IsAuthenticated.Returns(true);
        switchedUser.IsOperationalUser.Returns(true);
        switchedUser.IsSystemProtectedUser.Returns(false);
        switchedUser.ClaimTenantId.Returns(homeTenantA);
        switchedUser.TenantId.Returns(memberTenantB);

        var (scopeAllowed, scopeTenantId) = IdentityProviderScope.Resolve(
            switchedUser,
            targetTenantId: null
        );
        scopeAllowed.Should().BeTrue();
        scopeTenantId.Should().Be(homeTenantA);

        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc-b").Returns(tenantBIdpId);
        idEnc.TryDecrypt("enc-global").Returns(globalIdpId);

        var repo = Substitute.For<IIdentityProviderRepository>();
        repo.GetByIdAsync(tenantBIdpId, Arg.Any<CancellationToken>())
            .Returns(
                new IdentityProvider
                {
                    Id = tenantBIdpId,
                    TenantId = memberTenantB,
                    Name = "B Okta",
                    Slug = "okta",
                }
            );
        repo.GetByIdAsync(globalIdpId, Arg.Any<CancellationToken>())
            .Returns(
                new IdentityProvider
                {
                    Id = globalIdpId,
                    TenantId = null,
                    Name = "Google",
                    Slug = "google",
                }
            );

        var getById = new GetIdentityProviderByIdQueryHandler(
            repo,
            idEnc,
            CreateLocalizer(),
            switchedUser
        );
        (await getById.Handle(new GetIdentityProviderByIdQuery("enc-b"), CancellationToken.None))
            .IsFailure.Should()
            .BeTrue();
        (
            await getById.Handle(
                new GetIdentityProviderByIdQuery("enc-global"),
                CancellationToken.None
            )
        )
            .IsFailure.Should()
            .BeTrue();

        var getAll = new GetIdentityProvidersQueryHandler(repo, idEnc, switchedUser);
        repo.GetPagedAsync(1, 20, homeTenantA, null, Arg.Any<CancellationToken>()).Returns(([], 0));
        await getAll.Handle(new GetIdentityProvidersQuery(1, 20), CancellationToken.None);
        await repo.Received(1)
            .GetPagedAsync(1, 20, homeTenantA, null, Arg.Any<CancellationToken>());
        await repo.DidNotReceive()
            .GetPagedAsync(1, 20, memberTenantB, Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ScripeAsIdp_OAuthApplicationsAndSamlServer_StayIsolatedAlongsideCustomExternalIdps()
    {
        var dbName = $"ScripeIdpCompat_{Guid.NewGuid():N}";
        var tenantA = new Tenant
        {
            Id = Guid.NewGuid(),
            Code = "FALCON",
            Name = "Falcons",
            IsActive = true,
            Settings = new TenantSettings
            {
                TenantId = Guid.Empty,
                IdentityProviderMode = "custom",
            },
        };
        tenantA.Settings.TenantId = tenantA.Id;

        var tenantB = new Tenant
        {
            Id = Guid.NewGuid(),
            Code = "AHLY",
            Name = "Ahly",
            IsActive = true,
            Settings = new TenantSettings
            {
                TenantId = Guid.Empty,
                IdentityProviderMode = "inherit",
            },
        };
        tenantB.Settings.TenantId = tenantB.Id;

        var userA = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = tenantA.Id,
            Username = "user.a",
            Email = "admin.a@falcon.test",
            PasswordHash = "hash",
            IsActive = true,
            IsAccountActivated = true,
        };
        var customerAccountB = new CustomerAccount
        {
            Id = Guid.NewGuid(),
            TenantId = tenantB.Id,
            Username = "member.b",
            Email = "member.b@ahly.test",
            PasswordHash = "hash",
            IsActive = true,
            IsAccountActivated = true,
        };

        var appGlobal = new OAuthApplication
        {
            Id = Guid.NewGuid(),
            ClientId = "scripe-global-app",
            DisplayName = "Global Partner Portal",
            SamlSpEntityId = "https://global-sp.example",
            SamlAcsUrl = "https://global-sp.example/acs",
            Protocol = "saml",
            IsActive = true,
            TenantId = null,
        };
        var appTenantA = new OAuthApplication
        {
            Id = Guid.NewGuid(),
            ClientId = "scripe-falcon-sp",
            DisplayName = "Falcons Locker Room",
            SamlSpEntityId = "https://locker.falcon.example",
            SamlAcsUrl = "https://locker.falcon.example/acs",
            Protocol = "oidc",
            IsActive = true,
            TenantId = tenantA.Id,
        };

        await using (var setupCtx = IdentityTestDbContextFactory.Create(tenantId: null, dbName))
        {
            setupCtx.Tenants.AddRange(tenantA, tenantB);
            setupCtx.Users.Add(userA);
            setupCtx.CustomerAccounts.Add(customerAccountB);
            setupCtx.IdentityProviders.AddRange(
                new IdentityProvider
                {
                    Id = Guid.NewGuid(),
                    Name = "Google",
                    Slug = "google",
                    Protocol = "oidc",
                    TenantId = null,
                    IsActive = true,
                },
                new IdentityProvider
                {
                    Id = Guid.NewGuid(),
                    Name = "Falcon Entra",
                    Slug = "falcon-entra",
                    Protocol = "oidc",
                    TenantId = tenantA.Id,
                    IsActive = true,
                }
            );
            setupCtx.OAuthApplications.AddRange(appGlobal, appTenantA);
            await setupCtx.SaveChangesAsync();
        }

        await using var ctx = IdentityTestDbContextFactory.Create(tenantId: null, dbName);
        var oauthRepo = new OAuthApplicationRepository(ctx);
        var userRepo = new UserRepository(ctx, Substitute.For<ICurrentUser>());
        var customerAccountRepo = new CustomerAccountRepository(ctx);
        var tenantRepo = new TenantRepository(ctx);
        var loc = CreateLocalizer();

        // 1. OIDC & SAML app scoping: Tenant A principal accesses both Global & Tenant A SPs; Tenant B user only accesses Global SP
        var clientById = new GetOAuthApplicationByClientIdQueryHandler(oauthRepo, loc);
        (
            await clientById.Handle(
                new GetOAuthApplicationByClientIdQuery(appGlobal.ClientId, tenantB.Id),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();
        (
            await clientById.Handle(
                new GetOAuthApplicationByClientIdQuery(appTenantA.ClientId, tenantA.Id),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();
        (
            await clientById.Handle(
                new GetOAuthApplicationByClientIdQuery(appTenantA.ClientId, tenantB.Id),
                CancellationToken.None
            )
        )
            .IsFailure.Should()
            .BeTrue();

        var samlByIssuer = new GetOAuthApplicationBySamlIssuerQueryHandler(oauthRepo, loc);
        (
            await samlByIssuer.Handle(
                new GetOAuthApplicationBySamlIssuerQuery(appTenantA.SamlSpEntityId!, tenantA.Id),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();
        (
            await samlByIssuer.Handle(
                new GetOAuthApplicationBySamlIssuerQuery(appTenantA.SamlSpEntityId!, tenantB.Id),
                CancellationToken.None
            )
        )
            .IsFailure.Should()
            .BeTrue();

        // 2. ValidateOidcTokenPrincipal blocks Tenant B user redeeming Tenant A OAuth app, permits Tenant A user & Global app
        var validatePrincipal = new ValidateOidcTokenPrincipalQueryHandler(
            userRepo,
            customerAccountRepo,
            tenantRepo,
            oauthRepo,
            loc
        );
        (
            await validatePrincipal.Handle(
                new ValidateOidcTokenPrincipalQuery(
                    userA.Id,
                    IsOperationalUser: true,
                    appTenantA.ClientId
                ),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();
        (
            await validatePrincipal.Handle(
                new ValidateOidcTokenPrincipalQuery(
                    customerAccountB.Id,
                    IsOperationalUser: false,
                    appTenantA.ClientId
                ),
                CancellationToken.None
            )
        )
            .IsFailure.Should()
            .BeTrue();
        (
            await validatePrincipal.Handle(
                new ValidateOidcTokenPrincipalQuery(
                    customerAccountB.Id,
                    IsOperationalUser: false,
                    appGlobal.ClientId
                ),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();

        // 3. SCRIPE-as-IdP SAML AuthnRequest + Assertion signing continues working cleanly in Development
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Scheme = "https";
        httpContext.Request.Host = new HostString("api.scripe.org");
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(httpContext);
        var devEnv = Substitute.For<IHostEnvironment>();
        devEnv.EnvironmentName.Returns(Environments.Development);

        var samlServer = new SamlServerService(
            accessor,
            new ConfigurationBuilder().Build(),
            devEnv,
            NullLogger<SamlServerService>.Instance
        );
        var binding = new Saml2RedirectBinding { RelayState = "sp-ok" };
        binding.Bind(
            new Saml2AuthnRequest(
                new Saml2Configuration
                {
                    Issuer = appGlobal.SamlSpEntityId,
                    SingleSignOnDestination = new Uri(
                        "https://api.scripe.org/api/v1/auth/saml/sso"
                    ),
                }
            )
            {
                AssertionConsumerServiceUrl = new Uri(appGlobal.SamlAcsUrl!),
            }
        );
        httpContext.Request.Method = "GET";
        httpContext.Request.Path = "/api/v1/auth/saml/sso";
        httpContext.Request.QueryString = new QueryString(binding.RedirectLocation.Query);

        var processed = await samlServer.ProcessAuthnRequestAsync(appGlobal, httpContext.Request);
        processed.IsSuccess.Should().BeTrue();
        var assertionResult = await samlServer.GenerateAssertionAsync(
            appGlobal,
            processed.Value,
            userA.Email,
            new Dictionary<string, string> { ["email"] = userA.Email }
        );
        var content = assertionResult.Should().BeOfTypeAndWhich<ContentResult>().Subject;
        content.Content.Should().Contain(appGlobal.SamlAcsUrl);
        Encoding
            .UTF8.GetString(
                Convert.FromBase64String(
                    System.Net.WebUtility.HtmlDecode(
                        System
                            .Text.RegularExpressions.Regex.Match(
                                content.Content!,
                                @"name=""SAMLResponse""\s+value=""([^""]+)"""
                            )
                            .Groups[1]
                            .Value
                    )
                )
            )
            .Should()
            .Contain(appGlobal.SamlSpEntityId!);
    }
}
