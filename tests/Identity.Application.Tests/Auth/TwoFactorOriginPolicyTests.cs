using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Hosting;
using NSubstitute;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Regression tests proving both <see cref="VerifyCustomerAccount2FACommandHandler"/> and
/// <see cref="Verify2FACommandHandler"/> enforce <see cref="IAuthOriginPolicyEvaluator"/> before
/// password/TOTP verification: blocking <c>UserPortal</c> for customer accounts and foreign
/// tenant origins for both principal families while allowing central auth and own-tenant origins.
/// </summary>
public sealed class TwoFactorOriginPolicyTests
{
    private static readonly Guid TenantAId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TenantBId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        return l;
    }

    private static AuthOriginPolicyEvaluator CreateRealEvaluator()
    {
        var domainRepo = Substitute.For<ITenantDomainRepository>();
        var tenantA = new Tenant
        {
            Id = TenantAId,
            Code = "cluba",
            Name = "Club A",
            IsActive = true,
        };
        var tenantB = new Tenant
        {
            Id = TenantBId,
            Code = "clubb",
            Name = "Club B",
            IsActive = true,
        };
        domainRepo
            .GetActiveVerifiedByDomainAsync("portal.cluba.com", Arg.Any<CancellationToken>())
            .Returns(
                new TenantDomain
                {
                    Id = Guid.NewGuid(),
                    TenantId = TenantAId,
                    Domain = "portal.cluba.com",
                    IsVerified = true,
                    IsActive = true,
                    Tenant = tenantA,
                }
            );
        domainRepo
            .GetActiveVerifiedByDomainAsync("portal.clubb.com", Arg.Any<CancellationToken>())
            .Returns(
                new TenantDomain
                {
                    Id = Guid.NewGuid(),
                    TenantId = TenantBId,
                    Domain = "portal.clubb.com",
                    IsVerified = true,
                    IsActive = true,
                    Tenant = tenantB,
                }
            );

        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(Environments.Production);

        return new AuthOriginPolicyEvaluator(
            domainRepo,
            MsOptions.Create(
                new TenancySettings
                {
                    PlatformDomain = "admin.scripe.org",
                    FrontendBaseUrl = "https://admin.scripe.org",
                    AuthBaseUrl = "https://auth.scripe.org",
                }
            ),
            hostEnvironment: env
        );
    }

    [Theory]
    [InlineData("https://admin.scripe.org", true)]
    [InlineData("https://portal.clubb.com", true)]
    [InlineData("https://auth.scripe.org", false)]
    [InlineData("https://portal.cluba.com", false)]
    public async Task VerifyCustomerAccount2FA_EnforcesOriginFenceBeforePasswordVerification(
        string origin,
        bool expectForbidden
    )
    {
        var customerAccountId = Guid.NewGuid();
        var customerAccount = new CustomerAccount
        {
            Id = customerAccountId,
            TenantId = TenantAId,
            Username = "member.a",
            Email = "member@cluba.test",
            PasswordHash = "hash",
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "SECRET",
            Tenant = new Tenant
            {
                Id = TenantAId,
                Code = "cluba",
                Name = "Club A",
                IsActive = true,
            },
        };

        var repo = Substitute.For<ICustomerAccountRepository>();
        repo.GetByUsernameOrEmailAsync("member.a", Arg.Any<CancellationToken>())
            .Returns(customerAccount);
        repo.GetByIdTrackedWithTenantAsync(customerAccountId, Arg.Any<CancellationToken>())
            .Returns(customerAccount);
        repo.GetByIdIgnoreFiltersAsync(customerAccountId, Arg.Any<CancellationToken>())
            .Returns(customerAccount);
        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Verify(Arg.Any<string>(), Arg.Any<string>()).Returns(false);

        var handler = new VerifyCustomerAccount2FACommandHandler(
            repo,
            Substitute.For<IRefreshTokenRepository>(),
            hasher,
            Substitute.For<IJwtService>(),
            Substitute.For<ITfaService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<ICurrentUser>(),
            MsOptions.Create(new SecurityOptions()),
            Substitute.For<ITwoFactorPendingTicketService>(),
            CreateLocalizer(),
            authOriginPolicyEvaluator: CreateRealEvaluator()
        );

        var result = await handler.Handle(
            new VerifyCustomerAccount2FACommand(
                "member.a",
                "wrong-password",
                "123456",
                RequestOrigin: origin
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        if (expectForbidden)
        {
            result.Error.Code.Should().Be("CROSS_TENANT_ORIGIN_FORBIDDEN");
            hasher.DidNotReceive().Verify(Arg.Any<string>(), Arg.Any<string>());
        }
        else
        {
            result.Error.Code.Should().Be(ErrorCodes.InvalidCredentials);
            hasher.Received(1).Verify("wrong-password", "hash");
        }
    }

    [Theory]
    [InlineData("https://portal.clubb.com", true)]
    [InlineData("https://auth.scripe.org", false)]
    [InlineData("https://portal.cluba.com", false)]
    [InlineData("https://admin.scripe.org", false)]
    public async Task Verify2FA_OperationalUser_EnforcesOriginFenceBeforePasswordVerification(
        string origin,
        bool expectForbidden
    )
    {
        var userId = Guid.NewGuid();
        var operationalUser = new User
        {
            Id = userId,
            TenantId = TenantAId,
            Username = "op.a",
            Email = "op@cluba.test",
            PasswordHash = "hash",
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "SECRET",
            Tenant = new Tenant
            {
                Id = TenantAId,
                Code = "cluba",
                Name = "Club A",
                IsActive = true,
            },
        };

        var repo = Substitute.For<IUserRepository>();
        repo.GetByIdentifierForLoginAsync("op.a", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(operationalUser);
        repo.GetByIdIgnoreFiltersAsync(userId, Arg.Any<CancellationToken>())
            .Returns(operationalUser);
        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Verify(Arg.Any<string>(), Arg.Any<string>()).Returns(false);

        var handler = new Verify2FACommandHandler(
            repo,
            Substitute.For<IRefreshTokenRepository>(),
            hasher,
            Substitute.For<IJwtService>(),
            Substitute.For<ITfaService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IUserSecurityService>(),
            Substitute.For<IUserPermissionCache>(),
            Substitute.For<IAuditService>(),
            MsOptions.Create(new SecurityOptions()),
            CreateLocalizer(),
            Substitute.For<IMapper>(),
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<ISubscriptionStatusProvider>(),
            Substitute.For<ITwoFactorPendingTicketService>(),
            authOriginPolicyEvaluator: CreateRealEvaluator()
        );

        var result = await handler.Handle(
            new Verify2FACommand("op.a", "wrong-password", "123456", RequestOrigin: origin),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        if (expectForbidden)
        {
            result.Error.Code.Should().Be("CROSS_TENANT_ORIGIN_FORBIDDEN");
            hasher.DidNotReceive().Verify(Arg.Any<string>(), Arg.Any<string>());
        }
        else
        {
            result.Error.Code.Should().Be(ErrorCodes.InvalidCredentials);
            hasher.Received(1).Verify("wrong-password", "hash");
        }
    }
}
