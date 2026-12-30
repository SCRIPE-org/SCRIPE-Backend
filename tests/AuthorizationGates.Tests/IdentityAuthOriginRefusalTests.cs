using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Settings;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Commands.CustomerAccount;
using Identity.Application.Options;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Hosting;
using NSubstitute;
using CustomerAccountEntity = Identity.Domain.Entities.CustomerAccount;
using DomainUser = Identity.Domain.Entities.User;
using MsOptions = Microsoft.Extensions.Options.Options;
using TenantEntity = Identity.Domain.Entities.Tenant;

namespace AuthorizationGates.Tests;

/// <summary>
/// Authorization and origin-boundary refusal gates verifying that enabling central authentication
/// on <c>https://auth.scripe.org</c> never weakens <c>SsoOnly</c>, Workforce/Consumer portal
/// isolation, tenant origin ownership, or cross-portal refresh token separation.
/// </summary>
public sealed class IdentityAuthOriginRefusalTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid CustomerAccountAId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid UserAId = Guid.Parse("44444444-4444-4444-4444-444444444444");

    private readonly PassthroughLocalizer _l = new();

    private static AuthOriginPolicyEvaluator CreateProductionEvaluator(
        ITenantDomainRepository? repo = null
    )
    {
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(Environments.Production);
        return new AuthOriginPolicyEvaluator(
            repo ?? Substitute.For<ITenantDomainRepository>(),
            MsOptions.Create(
                new TenancySettings
                {
                    PlatformDomain = "admin.scripe.org",
                    FrontendBaseUrl = "https://admin.scripe.org",
                    DevFrontendBaseUrl = "http://localhost:3000",
                    AuthBaseUrl = "https://auth.scripe.org",
                }
            ),
            hostEnvironment: env
        );
    }

    [Fact]
    public async Task UserLogin_RefusesConsumerLoginFromUserPortalOrLookalikeOrigin_WhilePermittingOwnTenant()
    {
        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Verify("Pass#1234", "user-hash").Returns(true);
        hasher
            .Verify(Arg.Any<string>(), ConstantTimePasswordVerificationHelper.DummyPasswordHash)
            .Returns(false);

        var user = new CustomerAccountEntity
        {
            Id = CustomerAccountAId,
            TenantId = TenantA,
            Username = "member.ahly",
            Email = "member@ahly.test",
            PasswordHash = "user-hash",
            IsActive = true,
            IsAccountActivated = true,
            Tenant = new TenantEntity
            {
                Id = TenantA,
                Code = "ahly",
                Name = "Ahly",
                IsActive = true,
            },
        };

        var userRepo = Substitute.For<ICustomerAccountRepository>();
        userRepo
            .GetByUsernameOrEmailAsync("member.ahly", Arg.Any<CancellationToken>())
            .Returns(user);

        var jwt = Substitute.For<IJwtService>();
        jwt.GenerateCustomerAccountToken(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Any<DateTimeOffset?>(),
                Arg.Any<int?>()
            )
            .Returns("user-jwt");
        jwt.GenerateRefreshToken().Returns("user-rt");

        var handler = new CustomerAccountLoginCommandHandler(
            userRepo,
            Substitute.For<IRefreshTokenRepository>(),
            hasher,
            jwt,
            Substitute.For<IIdentityUnitOfWork>(),
            MsOptions.Create(new SecurityOptions()),
            _l,
            authOriginPolicyEvaluator: CreateProductionEvaluator()
        );

        var userPortalRefusal = await handler.Handle(
            new CustomerAccountLoginCommand(
                "member.ahly",
                "Pass#1234",
                "Web",
                "127.0.0.1",
                RequestOrigin: "https://admin.scripe.org"
            ),
            CancellationToken.None
        );
        userPortalRefusal.IsFailure.Should().BeTrue();
        userPortalRefusal.Error.Code.Should().Be("CROSS_TENANT_ORIGIN_FORBIDDEN");

        var lookalikeRefusal = await handler.Handle(
            new CustomerAccountLoginCommand(
                "member.ahly",
                "Pass#1234",
                "Web",
                "127.0.0.1",
                RequestOrigin: "https://ahly.admin.evil.com"
            ),
            CancellationToken.None
        );
        lookalikeRefusal.IsFailure.Should().BeTrue();
        lookalikeRefusal.Error.Code.Should().Be("CROSS_TENANT_ORIGIN_FORBIDDEN");

        var crossTenantRefusal = await handler.Handle(
            new CustomerAccountLoginCommand(
                "member.ahly",
                "Pass#1234",
                "Web",
                "127.0.0.1",
                RequestOrigin: "https://bravo.admin.scripe.org"
            ),
            CancellationToken.None
        );
        crossTenantRefusal.IsFailure.Should().BeTrue();
        crossTenantRefusal.Error.Code.Should().Be("CROSS_TENANT_ORIGIN_FORBIDDEN");

        var validOwnOrigin = await handler.Handle(
            new CustomerAccountLoginCommand(
                "member.ahly",
                "Pass#1234",
                "Web",
                "127.0.0.1",
                RequestOrigin: "https://ahly.admin.scripe.org"
            ),
            CancellationToken.None
        );
        validOwnOrigin.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task RefreshToken_RefusesUserTokenOnUserPortalEndpoint_AndEnforcesOriginPolicy()
    {
        var operationalUser = new DomainUser
        {
            Id = UserAId,
            TenantId = TenantA,
            Username = "ahly.user",
            Email = "admin@ahly.test",
            IsActive = true,
            IsAccountActivated = true,
            Tenant = new TenantEntity
            {
                Id = TenantA,
                Code = "ahly",
                Name = "Ahly",
                IsActive = true,
            },
        };

        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        refreshRepo
            .GetByTokenAsync("rt-user", Arg.Any<CancellationToken>())
            .Returns(
                new RefreshToken
                {
                    Id = Guid.NewGuid(),
                    UserId = UserAId,
                    TenantId = TenantA,
                    Token = "rt-user",
                    CreatedAt = DateTime.UtcNow.AddMinutes(-5),
                    ExpiresAt = DateTime.UtcNow.AddHours(1),
                }
            );

        var revCache = Substitute.For<IAccountRevocationCache>();
        revCache
            .IsTokenRevokedAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var userRepo = Substitute.For<IUserRepository>();
        userRepo.GetWithRolesAsync(UserAId, Arg.Any<CancellationToken>()).Returns(operationalUser);

        var handler = new RefreshTokenCommandHandler(
            refreshRepo,
            userRepo,
            Substitute.For<ICustomerAccountRepository>(),
            Substitute.For<IJwtService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IUserSecurityService>(),
            Substitute.For<IUserPermissionCache>(),
            revCache,
            Substitute.For<ISubscriptionStatusProvider>(),
            _l,
            Substitute.For<AstraFlow.Mapper.IMapper>(),
            authOriginPolicyEvaluator: CreateProductionEvaluator()
        );

        var crossPortal = await handler.Handle(
            new RefreshTokenCommand(
                "rt-user",
                "Web",
                "127.0.0.1",
                RequestOrigin: "https://auth.scripe.org",
                ExpectedPrincipalType: "customer_account"
            ),
            CancellationToken.None
        );
        crossPortal.IsFailure.Should().BeTrue();
        crossPortal.Error.Code.Should().Be("CROSS_PORTAL_PRINCIPAL_MISMATCH");

        var nonDefaultPort = await handler.Handle(
            new RefreshTokenCommand(
                "rt-user",
                "Web",
                "127.0.0.1",
                RequestOrigin: "https://auth.scripe.org:8443",
                ExpectedPrincipalType: "user"
            ),
            CancellationToken.None
        );
        nonDefaultPort.IsFailure.Should().BeTrue();
        nonDefaultPort.Error.Code.Should().Be("CROSS_TENANT_ORIGIN_FORBIDDEN");
    }
}
