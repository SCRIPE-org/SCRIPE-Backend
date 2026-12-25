using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Regression tests verifying cross-tenant <c>ReturnOrigin</c> suppression on workspace selection
/// and strict rejection of platform API / identity self-hosts during post-MFA handoff minting.
/// </summary>
public sealed class CustomDomainOriginHardeningTests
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
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci => Guid.TryParse(ci.ArgAt<string>(0), out var id) ? id : null);
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.ArgAt<Guid>(0).ToString("D"));
        return enc;
    }

    [Fact]
    public async Task CompleteWorkspaceSelection_CrossTenantCustomDomainWith2FA_NullsReturnOriginAndHandoff()
    {
        var cache = CreateCache();
        var clubA = new Tenant
        {
            Id = Guid.NewGuid(),
            Code = "cluba",
            Name = "Club A",
            IsActive = true,
        };
        var domainA = new TenantDomain
        {
            Id = Guid.NewGuid(),
            TenantId = clubA.Id,
            Domain = "portal.cluba.com",
            IsVerified = true,
            IsActive = true,
            Tenant = clubA,
        };
        var clubB = new Tenant
        {
            Id = Guid.NewGuid(),
            Code = "clubb",
            Name = "Club B",
            IsActive = true,
        };
        var adminB = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = clubB.Id,
            Tenant = clubB,
            Email = "admin@example.org",
            Username = "admin.b",
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
        };

        var providerId = Guid.NewGuid();
        var rawToken = ExternalAuthTokenHash.NewToken();
        await cache.SetAsync(
            $"auth:ext-ws-select:{ExternalAuthTokenHash.Hash(rawToken)}",
            new SsoTempLoginData
            {
                IdentityProviderId = providerId,
                ProviderId = providerId.ToString("D"),
                ProviderName = "Google",
                ProviderKey = "sub-123",
                Email = adminB.Email,
                AdminIds = [adminB.Id],
                Protocol = "oidc",
                StaySignedIn = true,
                ReturnOrigin = "https://portal.cluba.com",
                ReturnPath = "/dashboard",
            },
            TimeSpan.FromMinutes(5)
        );

        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .GetByIdsWithTenantAsync(Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([adminB]);
        var extLoginRepo = Substitute.For<IExternalLoginRepository>();
        extLoginRepo
            .GetByAdminAndIdentityProviderAsync(
                adminB.Id,
                providerId,
                "Google",
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new ExternalLogin
                {
                    Id = Guid.NewGuid(),
                    UserId = adminB.Id,
                    IdentityProviderId = providerId,
                    ProviderName = "Google",
                    ProviderKey = "sub-123",
                    Email = adminB.Email,
                }
            );
        var extSession = Substitute.For<IExternalAdminSessionService>();
        extSession
            .CompleteLoginAsync(
                adminB.Id,
                "oidc",
                false,
                false,
                true,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new ExternalAdminLoginOutcome(
                        Requires2FA: true,
                        TwoFactorPendingToken: "pending-mfa-b",
                        AccessToken: string.Empty,
                        RefreshToken: string.Empty,
                        ExpiresAt: DateTime.MinValue,
                        MustChangePassword: false,
                        StaySignedIn: true,
                        SubscriptionStatus: null,
                        GracePhase: null,
                        EditionName: null
                    )
                )
            );

        var handoffStore = Substitute.For<IExternalAuthHandoffStore>();
        var redirectValidator = Substitute.For<IExternalRedirectUriValidator>();
        redirectValidator
            .IsAllowedAsync("https://portal.cluba.com", Arg.Any<CancellationToken>())
            .Returns(true);
        var domainRepo = Substitute.For<ITenantDomainRepository>();
        domainRepo
            .GetActiveVerifiedByDomainAsync("portal.cluba.com", Arg.Any<CancellationToken>())
            .Returns(domainA);

        var handler = new CompleteOidcWorkspaceSelectionCommandHandler(
            cache,
            CreateIdEncryption(),
            adminRepo,
            extLoginRepo,
            extSession,
            CreateLocalizer(),
            domainRepo,
            handoffStore: handoffStore,
            federationOptions: MsOptions.Create(
                new CentralFederationOptions { Enabled = true, EnableUnifiedHandoffTicket = true }
            ),
            redirectUriValidator: redirectValidator
        );

        var result = await handler.Handle(
            new CompleteOidcWorkspaceSelectionCommand(
                rawToken,
                clubB.Id.ToString("D"),
                "127.0.0.1"
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("CROSS_TENANT_ORIGIN_FORBIDDEN");
        await extSession
            .DidNotReceiveWithAnyArgs()
            .CompleteLoginAsync(default, default!, default, default, default, default, default);
        await handoffStore
            .DidNotReceive()
            .CreateAsync(Arg.Any<ExternalAuthHandoffTicket>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("https://api.scripe.org")]
    [InlineData("https://identity.scripe.org")]
    public async Task Verify2FA_PlatformApiOrIdentitySelfHostReturnOrigin_RejectsWithInvalidReturnOrigin(
        string selfHostOrigin
    )
    {
        var cache = CreateCache();
        var pendingTickets = new TwoFactorPendingTicketService(cache);
        var clubA = new Tenant
        {
            Id = Guid.NewGuid(),
            Code = "cluba",
            Name = "Club A",
            IsActive = true,
        };
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = clubA.Id,
            Tenant = clubA,
            Email = "admin@cluba.org",
            Username = "admin.cluba",
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "$tfa1$plain",
        };
        var pendingToken = await pendingTickets.IssueAsync(admin.Id, "oidc", staySignedIn: false);

        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .GetByIdTrackedWithTenantAsync(admin.Id, Arg.Any<CancellationToken>())
            .Returns(admin);
        adminRepo.GetByIdIgnoreFiltersAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);

        var redirectValidator = Substitute.For<IExternalRedirectUriValidator>();
        redirectValidator
            .IsAllowedAsync(selfHostOrigin, Arg.Any<CancellationToken>())
            .Returns(true);

        var handler = new Verify2FACommandHandler(
            adminRepo,
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IPasswordHasher>(),
            Substitute.For<IJwtService>(),
            Substitute.For<ITfaService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAdminSecurityService>(),
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<IAuditService>(),
            MsOptions.Create(new SecurityOptions()),
            CreateLocalizer(),
            Substitute.For<IMapper>(),
            CreateIdEncryption(),
            Substitute.For<ISubscriptionStatusProvider>(),
            pendingTickets,
            handoffStore: Substitute.For<IExternalAuthHandoffStore>(),
            redirectUriValidator: redirectValidator,
            tenantDomainRepository: Substitute.For<ITenantDomainRepository>(),
            federationOptions: MsOptions.Create(
                new CentralFederationOptions { Enabled = true, EnableUnifiedHandoffTicket = true }
            )
        );

        var result = await handler.Handle(
            new Verify2FACommand(
                Identifier: string.Empty,
                Password: null,
                TwoFactorCode: "123456",
                TwoFactorPendingToken: pendingToken,
                ReturnOrigin: selfHostOrigin
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("INVALID_RETURN_ORIGIN");
    }
}
