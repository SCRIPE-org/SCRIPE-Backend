using System.Text.Json;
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
using CustomerAccountEntity = Identity.Domain.Entities.CustomerAccount;
using DomainUser = Identity.Domain.Entities.User;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace API.UnitTests.Security;

/// <summary>
/// Unit tests verifying that <see cref="Verify2FACommandHandler"/> and
/// <see cref="VerifyCustomerAccount2FACommandHandler"/> mark <c>IsExternalSsoFlow = true</c> strictly for
/// federated SSO pending-ticket challenges (<c>oidc</c>, <c>oauth2</c>, <c>saml</c>) and never for
/// native password, magic-link, or phone-OTP 2FA challenges, and never serialize the internal flag.
/// </summary>
public sealed class VerifyTwoFactorExternalSsoScopeTests
{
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
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.ArgAt<Guid>(0).ToString("D"));
        enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci => Guid.TryParse(ci.ArgAt<string>(0), out var g) ? g : null);
        return enc;
    }

    private static TwoFactorPendingTicketService CreatePendingTicketService() =>
        new(
            new MemoryCacheService(
                new MemoryCache(new MemoryCacheOptions()),
                NullLogger<MemoryCacheService>.Instance
            )
        );

    [Theory]
    [InlineData("oidc", true)]
    [InlineData("oauth2", true)]
    [InlineData("saml", true)]
    [InlineData("magic-link", false)]
    [InlineData("phone-otp", false)]
    [InlineData(null, false)]
    public async Task Verify2FA_User_SetsIsExternalSsoFlow_StrictlyForFederatedPendingTickets(
        string? ticketSource,
        bool expectedExternalSso
    )
    {
        var pendingTickets = CreatePendingTicketService();
        var tenant = new Tenant
        {
            Id = Guid.NewGuid(),
            Code = "cluba",
            Name = "Club A",
            IsActive = true,
        };
        var operationalUser = new DomainUser
        {
            Id = Guid.NewGuid(),
            Username = "operationalUser-a",
            Email = "admin@cluba.example.com",
            PasswordHash = "hashed-pw",
            TenantId = tenant.Id,
            Tenant = tenant,
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "JBSWY3DPEHPK3PXP",
        };

        var pendingToken = ticketSource is not null
            ? await pendingTickets.IssueAsync(operationalUser.Id, ticketSource, staySignedIn: true)
            : null;

        var userRepo = Substitute.For<IUserRepository>();
        userRepo
            .GetByIdTrackedWithTenantAsync(operationalUser.Id, Arg.Any<CancellationToken>())
            .Returns(operationalUser);
        userRepo.GetByIdIgnoreFiltersAsync(operationalUser.Id, Arg.Any<CancellationToken>()).Returns(operationalUser);
        userRepo
            .GetByIdentifierForLoginAsync(
                operationalUser.Email,
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(operationalUser);

        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Verify("ValidPass!1", operationalUser.PasswordHash).Returns(true);

        var tfa = Substitute.For<ITfaService>();
        tfa.VerifyCodeWithStep(operationalUser.TwoFactorSecret!, "123456", out Arg.Any<long>())
            .Returns(ci =>
            {
                ci[2] = 42L;
                return true;
            });

        var sessionIssuer = Substitute.For<ISessionIssuerService>();
        sessionIssuer
            .IssueUserSessionAsync(
                Arg.Any<UserSessionIssueRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new SessionIssueResult(
                        new TokenResponse(
                            AccessToken: "operationalUser-jwt",
                            RefreshToken: "operationalUser-rt",
                            ExpiresAt: DateTime.UtcNow.AddMinutes(15),
                            StaySignedIn: true
                        ),
                        IssuedRefreshToken: null,
                        UserTokenData: null,
                        UsedPendingTicketChallenge: false
                    )
                )
            );

        var handler = new Verify2FACommandHandler(
            userRepo,
            Substitute.For<IRefreshTokenRepository>(),
            hasher,
            Substitute.For<IJwtService>(),
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IUserSecurityService>(),
            Substitute.For<IUserPermissionCache>(),
            Substitute.For<IAuditService>(),
            MsOptions.Create(new SecurityOptions()),
            CreateLocalizer(),
            Substitute.For<IMapper>(),
            CreateIdEncryption(),
            Substitute.For<ISubscriptionStatusProvider>(),
            pendingTickets,
            sessionIssuerService: sessionIssuer
        );

        var command = pendingToken is not null
            ? new Verify2FACommand(
                string.Empty,
                null,
                "123456",
                TwoFactorPendingToken: pendingToken
            )
            : new Verify2FACommand(
                operationalUser.Email,
                "ValidPass!1",
                "123456",
                TenantId: tenant.Id.ToString("D")
            );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.IsExternalSsoFlow.Should().Be(expectedExternalSso);
        JsonSerializer
            .Serialize(result.Value)
            .ToLowerInvariant()
            .Should()
            .NotContain("isexternalssoflow");
    }

    [Theory]
    [InlineData("oidc", true)]
    [InlineData("saml", true)]
    [InlineData("magic-link", false)]
    [InlineData(null, false)]
    public async Task Verify2FA_CustomerAccount_SetsIsExternalSsoFlow_StrictlyForFederatedPendingTickets(
        string? ticketSource,
        bool expectedExternalSso
    )
    {
        var pendingTickets = CreatePendingTicketService();
        var tenant = new Tenant
        {
            Id = Guid.NewGuid(),
            Code = "cluba",
            Name = "Club A",
            IsActive = true,
        };
        var user = new CustomerAccountEntity
        {
            Id = Guid.NewGuid(),
            Username = "user-a",
            Email = "user@cluba.example.com",
            PasswordHash = "hashed-pw",
            TenantId = tenant.Id,
            Tenant = tenant,
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "JBSWY3DPEHPK3PXP",
        };

        var pendingToken = ticketSource is not null
            ? await pendingTickets.IssueForCustomerAccountAsync(
                user.Id,
                ticketSource,
                staySignedIn: false
            )
            : null;

        var userRepo = Substitute.For<ICustomerAccountRepository>();
        userRepo.GetByIdTrackedWithTenantAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        userRepo.GetByIdIgnoreFiltersAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        userRepo.GetByUsernameOrEmailAsync(user.Email, Arg.Any<CancellationToken>()).Returns(user);

        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Verify("ValidPass!1", user.PasswordHash).Returns(true);

        var tfa = Substitute.For<ITfaService>();
        tfa.VerifyCodeWithStep(user.TwoFactorSecret!, "654321", out Arg.Any<long>())
            .Returns(ci =>
            {
                ci[2] = 77L;
                return true;
            });

        var sessionIssuer = Substitute.For<ISessionIssuerService>();
        sessionIssuer
            .IssueCustomerAccountSessionAsync(
                Arg.Any<CustomerAccountSessionIssueRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new SessionIssueResult(
                        new TokenResponse(
                            AccessToken: "user-jwt",
                            RefreshToken: "user-rt",
                            ExpiresAt: DateTime.UtcNow.AddMinutes(15)
                        ),
                        IssuedRefreshToken: null,
                        UserTokenData: null,
                        UsedPendingTicketChallenge: false
                    )
                )
            );

        var handler = new VerifyCustomerAccount2FACommandHandler(
            userRepo,
            Substitute.For<IRefreshTokenRepository>(),
            hasher,
            Substitute.For<IJwtService>(),
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<ICurrentUser>(),
            MsOptions.Create(new SecurityOptions()),
            pendingTickets,
            CreateLocalizer(),
            sessionIssuerService: sessionIssuer
        );

        var command = pendingToken is not null
            ? new VerifyCustomerAccount2FACommand(
                string.Empty,
                null,
                "654321",
                TwoFactorPendingToken: pendingToken
            )
            : new VerifyCustomerAccount2FACommand(user.Email, "ValidPass!1", "654321");

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.IsExternalSsoFlow.Should().Be(expectedExternalSso);
        JsonSerializer
            .Serialize(result.Value)
            .ToLowerInvariant()
            .Should()
            .NotContain("isexternalssoflow");
    }
}
