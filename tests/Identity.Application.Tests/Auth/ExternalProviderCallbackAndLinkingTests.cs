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

        var falconAdmin = new Admin { Id = Guid.NewGuid(), TenantId = falcon.Id, Tenant = falcon, Email = "alice@club.org", IsActive = true, IsAccountActivated = true };
        var ahlyAdmin = new Admin { Id = Guid.NewGuid(), TenantId = ahly.Id, Tenant = ahly, Email = "alice@club.org", IsActive = true, IsAccountActivated = true };
        var falconUser = new User { Id = Guid.NewGuid(), TenantId = falcon.Id, Tenant = falcon, Username = "u.falcon", Email = "u@club.org", IsActive = true, IsAccountActivated = true };
        var globalIdpId = Guid.NewGuid();

        var oidcClient = Substitute.For<IOidcClientService>();
        var extRepo = Substitute.For<IExternalLoginRepository>();
        var adminRepo = Substitute.For<IAdminRepository>();
        var userRepo = Substitute.For<IUserRepository>();
        var domainRepo = Substitute.For<ITenantDomainRepository>();

        extRepo.ListByIdentityProviderAndKeyAsync(globalIdpId, "sub-falcon", Arg.Any<CancellationToken>())
            .Returns([new ExternalLogin { Id = Guid.NewGuid(), AdminId = falconAdmin.Id, IdentityProviderId = globalIdpId, ProviderKey = "sub-falcon" }]);
        adminRepo.GetByIdsWithTenantAsync(Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([falconAdmin]);
        oidcClient.HandleCallbackAsync(globalIdpId, "c1", "s1", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new OidcUserInfo { Subject = "sub-falcon", Email = "alice@club.org", EmailVerified = true, IdentityProviderId = globalIdpId, ProviderName = "google", TenantId = null, EnabledForAdmins = true });

        var strictEnc = CreateStrictIdEncryption();
        var encGlobal = strictEnc.Encrypt(globalIdpId);
        var handler = new ProcessOidcCallbackCommandHandler(
            oidcClient,
            extRepo,
            adminRepo,
            userRepo,
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IJwtService>(),
            Substitute.For<IExternalAdminSessionService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            strictEnc,
            CreateCache(),
            CreateLocalizer(),
            tenantDomainRepository: domainRepo
        );

        var blockedLinked = await handler.Handle(new ProcessOidcCallbackCommand(encGlobal, "c1", null, "s1", "https://cb", null), CancellationToken.None);
        blockedLinked.IsFailure.Should().BeTrue();
        blockedLinked.Error.Code.Should().Be(ErrorCodes.Forbidden);

        // Unlinked Global OIDC admin discovery skips unverified domain & custom tenant (#270 #2)
        extRepo.ListByIdentityProviderAndKeyAsync(globalIdpId, "sub-unlinked", Arg.Any<CancellationToken>()).Returns([]);
        adminRepo.FindByEmailAcrossTenantsAsync("alice@club.org", Arg.Any<CancellationToken>()).Returns([falconAdmin, ahlyAdmin]);
        domainRepo.GetActiveVerifiedByDomainAsync("club.org", Arg.Any<CancellationToken>()).Returns((TenantDomain?)null);
        userRepo.FindByEmailAcrossTenantsAsync("alice@club.org", Arg.Any<CancellationToken>()).Returns([]);
        oidcClient.HandleCallbackAsync(globalIdpId, "c2", "s2", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new OidcUserInfo { Subject = "sub-unlinked", Email = "alice@club.org", EmailVerified = true, IdentityProviderId = globalIdpId, ProviderName = "google", TenantId = null, EnabledForAdmins = true, EnabledForUsers = true });

        var unverifiedDomainRes = await handler.Handle(new ProcessOidcCallbackCommand(encGlobal, "c2", null, "s2", "https://cb", null), CancellationToken.None);
        unverifiedDomainRes.IsSuccess.Should().BeTrue();
        unverifiedDomainRes.Value.NoLinkedAccount.Should().BeTrue();

        // Global User auto-link with TargetTenantId=falcon (custom mode) -> Forbidden
        userRepo.GetByEmailAsync("u@club.org", falcon.Id, Arg.Any<CancellationToken>()).Returns(falconUser);
        oidcClient.HandleCallbackAsync(globalIdpId, "c3", "s3", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new OidcUserInfo { Subject = "sub-u", Email = "u@club.org", EmailVerified = true, IdentityProviderId = globalIdpId, ProviderName = "google", TargetTenantId = falcon.Id, TenantId = null, EnabledForUsers = true });
        var blockedUser = await handler.Handle(new ProcessOidcCallbackCommand(encGlobal, "c3", null, "s3", "https://cb", null), CancellationToken.None);
        blockedUser.IsFailure.Should().BeTrue();
        blockedUser.Error.Code.Should().Be(ErrorCodes.Forbidden);

        // Independent tenant slugs ("okta" in Tenant A and Tenant B) link without cross-tenant collision
        var oktaBId = Guid.NewGuid();
        var oktaB = new IdentityProvider { Id = oktaBId, TenantId = ahly.Id, Name = "Okta B", Slug = "okta", EnabledForAdmins = true };
        var idpRepo = Substitute.For<IIdentityProviderRepository>();
        idpRepo.GetByIdAsync(oktaBId, Arg.Any<CancellationToken>()).Returns(oktaB);
        var linkExt = Substitute.For<IExternalLoginRepository>();
        linkExt.ListByIdentityProviderAndKeyAsync(oktaBId, "shared-sub", Arg.Any<CancellationToken>()).Returns([]);
        linkExt.GetByProviderAsync("okta", "shared-sub", Arg.Any<CancellationToken>())
            .Returns(new ExternalLogin { Id = Guid.NewGuid(), IdentityProviderId = Guid.NewGuid(), ProviderName = "okta", ProviderKey = "shared-sub" });
        var adminLinkRepo = Substitute.For<IAdminRepository>();
        adminLinkRepo.GetByIdAsync(ahlyAdmin.Id, Arg.Any<CancellationToken>()).Returns(ahlyAdmin);

        var linkHandler = new LinkAdminExternalAccountCommandHandler(linkExt, idpRepo, Substitute.For<IIdentityUnitOfWork>(), adminLinkRepo);
        var linkResult = await linkHandler.Handle(new LinkAdminExternalAccountCommand(ahlyAdmin.Id, oktaBId, "okta", "shared-sub", ahlyAdmin.Email, "Alice"), CancellationToken.None);
        linkResult.IsSuccess.Should().BeTrue();
    }
}
