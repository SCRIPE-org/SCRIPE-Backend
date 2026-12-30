using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Proves global (<c>TenantId == null</c>) and tenant-specific identity provider callbacks,
/// verified-domain auto-linking, <c>custom</c>-mode tenant policy enforcement, and same-slug
/// cross-tenant external account linking stay strictly isolated.
/// </summary>
public sealed class ExternalProviderCallbackAndLinkingTests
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

    [Fact]
    public async Task OidcCallbackAndLinking_EnforceGlobalDomainGuard_CustomTenantExclusion_AndIndependentTenantSlugs()
    {
        var falcon = new Tenant
        {
            Id = Guid.NewGuid(),
            Code = "FALCON",
            Name = "Falcon",
            IsActive = true,
            Settings = new TenantSettings { IdentityProviderMode = "custom" },
        };
        var ahly = new Tenant
        {
            Id = Guid.NewGuid(),
            Code = "AHLY",
            Name = "Ahly",
            IsActive = true,
            Settings = new TenantSettings { IdentityProviderMode = "inherit" },
        };

        var falconUser = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = falcon.Id,
            Tenant = falcon,
            Email = "alice@club.org",
            IsActive = true,
            IsAccountActivated = true,
        };
        var ahlyUser = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = ahly.Id,
            Tenant = ahly,
            Email = "alice@club.org",
            IsActive = true,
            IsAccountActivated = true,
        };
        var falconCustomerAccount = new CustomerAccount
        {
            Id = Guid.NewGuid(),
            TenantId = falcon.Id,
            Tenant = falcon,
            Username = "u.falcon",
            Email = "u@club.org",
            IsActive = true,
            IsAccountActivated = true,
        };
        var globalIdpId = Guid.NewGuid();

        var oidcClient = Substitute.For<IOidcClientService>();
        var extRepo = Substitute.For<IExternalLoginRepository>();
        var userRepo = Substitute.For<IUserRepository>();
        var customerAccountRepo = Substitute.For<ICustomerAccountRepository>();
        var domainRepo = Substitute.For<ITenantDomainRepository>();

        extRepo
            .ListByIdentityProviderAndKeyAsync(
                globalIdpId,
                "sub-falcon",
                Arg.Any<CancellationToken>()
            )
            .Returns([
                new ExternalLogin
                {
                    Id = Guid.NewGuid(),
                    UserId = falconUser.Id,
                    IdentityProviderId = globalIdpId,
                    ProviderKey = "sub-falcon",
                },
            ]);
        userRepo
            .GetByIdsWithTenantAsync(Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([falconUser]);
        oidcClient
            .HandleCallbackAsync(
                globalIdpId,
                "c1",
                "s1",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new OidcUserInfo
                {
                    Subject = "sub-falcon",
                    Email = "alice@club.org",
                    EmailVerified = true,
                    IdentityProviderId = globalIdpId,
                    ProviderName = "google",
                    TenantId = null,
                    EnabledForOperationalUsers = true,
                }
            );

        var strictEnc = CreateStrictIdEncryption();
        var encGlobal = strictEnc.Encrypt(globalIdpId);
        var handler = new ProcessOidcCallbackCommandHandler(
            oidcClient,
            extRepo,
            userRepo,
            customerAccountRepo,
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IJwtService>(),
            Substitute.For<IExternalUserSessionService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            strictEnc,
            CreateCache(),
            CreateLocalizer(),
            tenantDomainRepository: domainRepo
        );

        var blockedLinked = await handler.Handle(
            new ProcessOidcCallbackCommand(encGlobal, "c1", null, "s1", "https://cb", null),
            CancellationToken.None
        );
        blockedLinked.IsFailure.Should().BeTrue();
        blockedLinked.Error.Code.Should().Be(ErrorCodes.Forbidden);

        // Unlinked Global OIDC user discovery skips unverified domain & custom tenant (#270 #2)
        extRepo
            .ListByIdentityProviderAndKeyAsync(
                globalIdpId,
                "sub-unlinked",
                Arg.Any<CancellationToken>()
            )
            .Returns([]);
        userRepo
            .FindByEmailAcrossTenantsAsync("alice@club.org", Arg.Any<CancellationToken>())
            .Returns([falconUser, ahlyUser]);
        domainRepo
            .GetActiveVerifiedByDomainAsync("club.org", Arg.Any<CancellationToken>())
            .Returns((TenantDomain?)null);
        customerAccountRepo
            .FindByEmailAcrossTenantsAsync("alice@club.org", Arg.Any<CancellationToken>())
            .Returns([]);
        oidcClient
            .HandleCallbackAsync(
                globalIdpId,
                "c2",
                "s2",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new OidcUserInfo
                {
                    Subject = "sub-unlinked",
                    Email = "alice@club.org",
                    EmailVerified = true,
                    IdentityProviderId = globalIdpId,
                    ProviderName = "google",
                    TenantId = null,
                    EnabledForOperationalUsers = true,
                    EnabledForCustomerAccounts = true,
                }
            );

        var unverifiedDomainRes = await handler.Handle(
            new ProcessOidcCallbackCommand(encGlobal, "c2", null, "s2", "https://cb", null),
            CancellationToken.None
        );
        unverifiedDomainRes.IsSuccess.Should().BeTrue();
        unverifiedDomainRes.Value.NoLinkedAccount.Should().BeTrue();

        // Global User auto-link with TargetTenantId=falcon (custom mode) -> Forbidden
        customerAccountRepo
            .GetByEmailAsync("u@club.org", falcon.Id, Arg.Any<CancellationToken>())
            .Returns(falconCustomerAccount);
        oidcClient
            .HandleCallbackAsync(
                globalIdpId,
                "c3",
                "s3",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new OidcUserInfo
                {
                    Subject = "sub-u",
                    Email = "u@club.org",
                    EmailVerified = true,
                    IdentityProviderId = globalIdpId,
                    ProviderName = "google",
                    TargetTenantId = falcon.Id,
                    TenantId = null,
                    EnabledForCustomerAccounts = true,
                }
            );
        var blockedUser = await handler.Handle(
            new ProcessOidcCallbackCommand(encGlobal, "c3", null, "s3", "https://cb", null),
            CancellationToken.None
        );
        blockedUser.IsFailure.Should().BeTrue();
        blockedUser.Error.Code.Should().Be(ErrorCodes.Forbidden);

        // Independent tenant slugs ("okta" in Tenant A and Tenant B) link without cross-tenant collision
        var oktaBId = Guid.NewGuid();
        var oktaB = new IdentityProvider
        {
            Id = oktaBId,
            TenantId = ahly.Id,
            Name = "Okta B",
            Slug = "okta",
            EnabledForOperationalUsers = true,
        };
        var idpRepo = Substitute.For<IIdentityProviderRepository>();
        idpRepo.GetByIdAsync(oktaBId, Arg.Any<CancellationToken>()).Returns(oktaB);
        var linkExt = Substitute.For<IExternalLoginRepository>();
        linkExt
            .ListByIdentityProviderAndKeyAsync(oktaBId, "shared-sub", Arg.Any<CancellationToken>())
            .Returns([]);
        linkExt
            .GetByProviderAsync("okta", "shared-sub", Arg.Any<CancellationToken>())
            .Returns(
                new ExternalLogin
                {
                    Id = Guid.NewGuid(),
                    IdentityProviderId = Guid.NewGuid(),
                    ProviderName = "okta",
                    ProviderKey = "shared-sub",
                }
            );
        var userLinkRepo = Substitute.For<IUserRepository>();
        userLinkRepo.GetByIdAsync(ahlyUser.Id, Arg.Any<CancellationToken>()).Returns(ahlyUser);

        var linkHandler = new LinkUserExternalAccountCommandHandler(
            linkExt,
            idpRepo,
            Substitute.For<IIdentityUnitOfWork>(),
            userLinkRepo
        );
        var linkResult = await linkHandler.Handle(
            new LinkUserExternalAccountCommand(
                ahlyUser.Id,
                oktaBId,
                "okta",
                "shared-sub",
                ahlyUser.Email,
                "Alice"
            ),
            CancellationToken.None
        );
        linkResult.IsSuccess.Should().BeTrue();

        // Global OIDC purpose=link rejects custom-mode tenant user (#307 #2)
        userRepo
            .GetByIdIgnoreFiltersAsync(falconUser.Id, Arg.Any<CancellationToken>())
            .Returns(falconUser);
        oidcClient
            .HandleCallbackAsync(
                globalIdpId,
                "c-link",
                "s-link",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new OidcUserInfo
                {
                    Subject = "sub-link-blocked",
                    Email = falconUser.Email,
                    EmailVerified = true,
                    IdentityProviderId = globalIdpId,
                    ProviderName = "google",
                    TenantId = null,
                    EnabledForOperationalUsers = true,
                    Purpose = ExternalAuthPurposes.Link,
                    LinkUserId = falconUser.Id,
                    LinkTenantId = falcon.Id,
                }
            );
        var blockedOidcLink = await handler.Handle(
            new ProcessOidcCallbackCommand(encGlobal, "c-link", null, "s-link", "https://cb", null),
            CancellationToken.None
        );
        blockedOidcLink.IsFailure.Should().BeTrue();
        blockedOidcLink.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task SamlUserAndOidcLink_ResolvePrincipalTenantCode_WhenUserNavPropertyOmitted()
    {
        var club = new Tenant
        {
            Id = Guid.NewGuid(),
            Code = "cluba",
            Name = "Club A",
            IsActive = true,
        };
        var userNoNav = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = club.Id,
            Tenant = null,
            Email = "ceo@cluba.com",
            IsActive = true,
            IsAccountActivated = true,
        };
        var samlProvider = new IdentityProvider
        {
            Id = Guid.NewGuid(),
            TenantId = club.Id,
            Name = "Okta Club A",
            Slug = "okta-cluba",
            Protocol = "saml",
            IsActive = true,
            EnabledForOperationalUsers = true,
        };

        var idpRepo = Substitute.For<IIdentityProviderRepository>();
        idpRepo.GetByIdAsync(samlProvider.Id, Arg.Any<CancellationToken>()).Returns(samlProvider);
        var extRepo = Substitute.For<IExternalLoginRepository>();
        extRepo
            .ListByIdentityProviderAndKeyAsync(
                samlProvider.Id,
                "saml-sub-1",
                Arg.Any<CancellationToken>()
            )
            .Returns([
                new ExternalLogin
                {
                    Id = Guid.NewGuid(),
                    UserId = userNoNav.Id,
                    IdentityProviderId = samlProvider.Id,
                    ProviderKey = "saml-sub-1",
                },
            ]);
        var userRepo = Substitute.For<IUserRepository>();
        userRepo
            .GetByIdIgnoreFiltersAsync(userNoNav.Id, Arg.Any<CancellationToken>())
            .Returns(userNoNav);
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByIdWithSettingsAsync(club.Id, Arg.Any<CancellationToken>()).Returns(club);

        var sessionSvc = Substitute.For<IExternalUserSessionService>();
        sessionSvc
            .CompleteLoginAsync(
                userNoNav.Id,
                Arg.Any<string>(),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new ExternalUserLoginOutcome(
                        false,
                        null,
                        "jwt-a",
                        "ref-a",
                        DateTime.UtcNow.AddMinutes(15),
                        false,
                        false,
                        "Active",
                        null,
                        "Enterprise"
                    )
                )
            );

        var samlHandler = new AuthenticateExternalSamlUserCommandHandler(
            extRepo,
            userRepo,
            Substitute.For<ICustomerAccountRepository>(),
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IJwtService>(),
            sessionSvc,
            Substitute.For<ITwoFactorPendingTicketService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            idpRepo,
            CreateLocalizer(),
            idEncryption: CreateStrictIdEncryption(),
            tenantRepository: tenantRepo
        );

        var samlRes = await samlHandler.Handle(
            new AuthenticateExternalSamlUserCommand(
                samlProvider.Id,
                "saml-sub-1",
                "ceo@cluba.com",
                "CEO",
                null,
                false,
                TargetTenantId: null,
                TargetTenantCode: null
            ),
            CancellationToken.None
        );
        samlRes.IsSuccess.Should().BeTrue();
        samlRes.Value.TargetTenantId.Should().Be(club.Id);
        samlRes.Value.TargetTenantCode.Should().Be("cluba");

        // Reject anonymous/wrong-caller legacy POST OIDC link while resolving TargetTenantCode when caller matches
        var oidcClient = Substitute.For<IOidcClientService>();
        var oidcIdpId = Guid.NewGuid();
        var strictEnc = CreateStrictIdEncryption();
        var encOidc = strictEnc.Encrypt(oidcIdpId);
        oidcClient
            .HandleCallbackAsync(
                oidcIdpId,
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new OidcUserInfo
                {
                    Subject = "sub-oidc-link",
                    Email = userNoNav.Email,
                    EmailVerified = true,
                    IdentityProviderId = oidcIdpId,
                    ProviderName = "okta-cluba",
                    TenantId = club.Id,
                    EnabledForOperationalUsers = true,
                    Purpose = ExternalAuthPurposes.Link,
                    LinkUserId = userNoNav.Id,
                    LinkTenantId = club.Id,
                }
            );
        var linkExtRepo = Substitute.For<IExternalLoginRepository>();
        linkExtRepo
            .ListByIdentityProviderAndKeyAsync(
                oidcIdpId,
                "sub-oidc-link",
                Arg.Any<CancellationToken>()
            )
            .Returns([]);
        linkExtRepo
            .ListLegacyBySlugAndKeyAsync(
                "okta-cluba",
                "sub-oidc-link",
                Arg.Any<CancellationToken>()
            )
            .Returns([]);
        var oidcHandler = new ProcessOidcCallbackCommandHandler(
            oidcClient,
            linkExtRepo,
            userRepo,
            Substitute.For<ICustomerAccountRepository>(),
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IJwtService>(),
            sessionSvc,
            Substitute.For<IIdentityUnitOfWork>(),
            strictEnc,
            CreateCache(),
            CreateLocalizer(),
            Substitute.For<ITenantDomainRepository>(),
            tenantRepository: tenantRepo
        );

        var anonBlocked = await oidcHandler.Handle(
            new ProcessOidcCallbackCommand(
                encOidc,
                "c-anon",
                null,
                "s-anon",
                "https://cb",
                null,
                RequireAuthenticatedLinkCaller: true,
                AuthenticatedCallerId: null
            ),
            CancellationToken.None
        );
        anonBlocked.IsFailure.Should().BeTrue();
        anonBlocked.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await linkExtRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);

        var callerOk = await oidcHandler.Handle(
            new ProcessOidcCallbackCommand(
                encOidc,
                "c-ok",
                null,
                "s-ok",
                "https://cb",
                null,
                RequireAuthenticatedLinkCaller: true,
                AuthenticatedCallerId: userNoNav.Id
            ),
            CancellationToken.None
        );
        callerOk.IsSuccess.Should().BeTrue();
        callerOk.Value.TargetTenantId.Should().Be(club.Id);
        callerOk.Value.TargetTenantCode.Should().Be("cluba");
    }
}
