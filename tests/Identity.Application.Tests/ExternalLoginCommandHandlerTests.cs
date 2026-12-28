using AstraFlow.Assertions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

/// <summary>
/// Security regression tests for <see cref="ExternalLoginCommandHandler"/> and
/// <see cref="ExternalLoginCommandValidator"/> covering SEC-01.
/// </summary>
public sealed class ExternalLoginCommandHandlerTests
{
    private readonly IExternalAuthService _externalAuthService =
        Substitute.For<IExternalAuthService>();
    private readonly IExternalLoginRepository _externalLoginRepo =
        Substitute.For<IExternalLoginRepository>();
    private readonly ICustomerAccountRepository _customerAccountRepo =
        Substitute.For<ICustomerAccountRepository>();
    private readonly IRefreshTokenRepository _refreshTokenRepo =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IJwtService _jwtService = Substitute.For<IJwtService>();
    private readonly ITwoFactorPendingTicketService _pendingTickets =
        Substitute.For<ITwoFactorPendingTicketService>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    public ExternalLoginCommandHandlerTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _jwtService
            .GenerateCustomerAccountToken(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<Guid?>())
            .Returns("user-access-jwt");
        _jwtService.GenerateRefreshToken().Returns("user-refresh-token");
    }

    [Fact]
    public async Task Handle_ShouldResolveByExistingExternalLoginFirst_EvenWithoutEmail()
    {
        var tenantId = Guid.NewGuid();
        var customerAccount = CreateActiveCustomerAccount(tenantId);
        var linked = new ExternalLogin
        {
            Id = Guid.NewGuid(),
            CustomerAccountId = customerAccount.Id,
            ProviderName = "facebook",
            ProviderKey = "fb-sub-1",
        };

        _externalAuthService
            .ValidateTokenAsync("facebook", "fb-tok", Arg.Any<CancellationToken>())
            .Returns(
                new ExternalUserInfo("fb-sub-1", AuthProvider.Facebook, null, false, "A", "B", null)
            );
        _externalLoginRepo
            .GetByProviderAsync("facebook", "fb-sub-1", Arg.Any<CancellationToken>())
            .Returns(linked);
        _customerAccountRepo
            .GetByIdTrackedWithTenantAsync(customerAccount.Id, Arg.Any<CancellationToken>())
            .Returns(customerAccount);

        var result = await CreateSut()
            .Handle(
                new ExternalLoginCommand("Facebook", "fb-tok", "iOS", "127.0.0.1"),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
        result.Value.AccessToken.Should().Be("user-access-jwt");
        await _customerAccountRepo
            .DidNotReceiveWithAnyArgs()
            .FindByEmailAcrossTenantsAsync(default!, default);
    }

    [Fact]
    public async Task Handle_ShouldRejectAutoLink_WhenEmailNotVerified()
    {
        _externalAuthService
            .ValidateTokenAsync("facebook", "fb-tok", Arg.Any<CancellationToken>())
            .Returns(
                new ExternalUserInfo(
                    "fb-sub-new",
                    AuthProvider.Facebook,
                    "player@club.com",
                    EmailVerified: false,
                    null,
                    null,
                    null
                )
            );
        _externalLoginRepo
            .GetByProviderAsync("facebook", "fb-sub-new", Arg.Any<CancellationToken>())
            .Returns((ExternalLogin?)null);

        var result = await CreateSut()
            .Handle(
                new ExternalLoginCommand("facebook", "fb-tok", null, null),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("NO_LINKED_ACCOUNT");
        await _customerAccountRepo
            .DidNotReceiveWithAnyArgs()
            .FindByEmailAcrossTenantsAsync(default!, default);
    }

    [Fact]
    public async Task Handle_ShouldRejectAutoLink_WhenEmailMatchesUsersInMultipleTenants()
    {
        var customerAccountA = CreateActiveCustomerAccount(Guid.NewGuid(), "shared@club.com");
        var customerAccountB = CreateActiveCustomerAccount(Guid.NewGuid(), "shared@club.com");

        _externalAuthService
            .ValidateTokenAsync("google", "g-tok", Arg.Any<CancellationToken>())
            .Returns(
                new ExternalUserInfo(
                    "g-sub-1",
                    AuthProvider.Google,
                    "shared@club.com",
                    EmailVerified: true,
                    "A",
                    "B",
                    null
                )
            );
        _externalLoginRepo
            .GetByProviderAsync("google", "g-sub-1", Arg.Any<CancellationToken>())
            .Returns((ExternalLogin?)null);
        _customerAccountRepo
            .FindByEmailAcrossTenantsAsync("shared@club.com", Arg.Any<CancellationToken>())
            .Returns([customerAccountA, customerAccountB]);

        var result = await CreateSut()
            .Handle(
                new ExternalLoginCommand("google", "g-tok", null, null),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantInvalidContext);
        await _externalLoginRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task Handle_ShouldBlockSubjectSwap_WhenUserAlreadyLinkedToDifferentProviderKey()
    {
        var customerAccount = CreateActiveCustomerAccount(Guid.NewGuid(), "player@club.com");

        _externalAuthService
            .ValidateTokenAsync("google", "g-tok", Arg.Any<CancellationToken>())
            .Returns(
                new ExternalUserInfo(
                    "attacker-sub",
                    AuthProvider.Google,
                    "player@club.com",
                    EmailVerified: true,
                    null,
                    null,
                    null
                )
            );
        _externalLoginRepo
            .GetByProviderAsync("google", "attacker-sub", Arg.Any<CancellationToken>())
            .Returns((ExternalLogin?)null);
        _customerAccountRepo
            .FindByEmailAcrossTenantsAsync("player@club.com", Arg.Any<CancellationToken>())
            .Returns([customerAccount]);
        _externalLoginRepo
            .GetByCustomerAccountAndProviderAsync(
                customerAccount.Id,
                "google",
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new ExternalLogin
                {
                    Id = Guid.NewGuid(),
                    CustomerAccountId = customerAccount.Id,
                    ProviderName = "google",
                    ProviderKey = "legit-original-sub",
                }
            );

        var result = await CreateSut()
            .Handle(
                new ExternalLoginCommand("google", "g-tok", null, null),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Message.Should().Be("sso.subjectMismatch");
        await _externalLoginRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task Handle_ShouldEnforceLockoutSuspendedTenantAndInactiveStatus()
    {
        var tenantId = Guid.NewGuid();
        var lockedCustomerAccount = CreateActiveCustomerAccount(tenantId);
        lockedCustomerAccount.LockoutEnd = DateTime.UtcNow.AddMinutes(10);

        _externalAuthService
            .ValidateTokenAsync("google", "tok", Arg.Any<CancellationToken>())
            .Returns(
                new ExternalUserInfo(
                    "g-sub",
                    AuthProvider.Google,
                    lockedCustomerAccount.Email,
                    true,
                    null,
                    null,
                    null
                )
            );
        _externalLoginRepo
            .GetByProviderAsync("google", "g-sub", Arg.Any<CancellationToken>())
            .Returns(
                new ExternalLogin
                {
                    CustomerAccountId = lockedCustomerAccount.Id,
                    ProviderName = "google",
                    ProviderKey = "g-sub",
                }
            );
        _customerAccountRepo
            .GetByIdTrackedWithTenantAsync(lockedCustomerAccount.Id, Arg.Any<CancellationToken>())
            .Returns(lockedCustomerAccount);

        var lockedResult = await CreateSut()
            .Handle(new ExternalLoginCommand("google", "tok", null, null), CancellationToken.None);
        lockedResult.IsSuccess.Should().BeFalse();
        lockedResult.Error.Code.Should().Be(ErrorCodes.AccountLocked);

        // Suspended tenant
        lockedCustomerAccount.LockoutEnd = null;
        lockedCustomerAccount.Tenant.Suspend("Billing overdue");
        var suspendedResult = await CreateSut()
            .Handle(new ExternalLoginCommand("google", "tok", null, null), CancellationToken.None);
        suspendedResult.IsSuccess.Should().BeFalse();
        suspendedResult.Error.Code.Should().Be(ErrorCodes.AccountDeactivated);
    }

    [Fact]
    public async Task Handle_ShouldReturnTwoFactorPendingTicket_WhenUserHas2FaEnabled()
    {
        var customerAccount = CreateActiveCustomerAccount(Guid.NewGuid(), "mfa@club.com");
        customerAccount.IsTwoFactorEnabled = true;
        customerAccount.TwoFactorSecret = "BASE32SECRET";

        _externalAuthService
            .ValidateTokenAsync("google", "tok", Arg.Any<CancellationToken>())
            .Returns(
                new ExternalUserInfo(
                    "g-mfa-sub",
                    AuthProvider.Google,
                    "mfa@club.com",
                    true,
                    null,
                    null,
                    null
                )
            );
        _externalLoginRepo
            .GetByProviderAsync("google", "g-mfa-sub", Arg.Any<CancellationToken>())
            .Returns((ExternalLogin?)null);
        _customerAccountRepo
            .FindByEmailAcrossTenantsAsync("mfa@club.com", Arg.Any<CancellationToken>())
            .Returns([customerAccount]);
        _externalLoginRepo
            .GetByCustomerAccountAndProviderAsync(
                customerAccount.Id,
                "google",
                Arg.Any<CancellationToken>()
            )
            .Returns((ExternalLogin?)null);
        _pendingTickets
            .IssueForCustomerAccountAsync(
                customerAccount.Id,
                "user:external:google",
                false,
                Arg.Any<CancellationToken>()
            )
            .Returns("pending-ticket-xyz");

        var result = await CreateSut()
            .Handle(new ExternalLoginCommand("google", "tok", null, null), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Requires2FA.Should().BeTrue();
        result.Value.TwoFactorPendingToken.Should().Be("pending-ticket-xyz");
        result.Value.AccessToken.Should().BeEmpty();
        result.Value.RefreshToken.Should().BeEmpty();
        await _refreshTokenRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await _externalLoginRepo
            .Received(1)
            .AddAsync(
                Arg.Is<ExternalLogin>(e =>
                    e.CustomerAccountId == customerAccount.Id
                    && e.ProviderName == "google"
                    && e.ProviderKey == "g-mfa-sub"
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public void Validator_ShouldAcceptFullJwtLengthTokens()
    {
        var validator = new ExternalLoginCommandValidator();
        var jwtSizedToken = new string('a', 1500);

        var result = validator.Validate(
            new ExternalLoginCommand("google", jwtSizedToken, null, null)
        );
        result.IsValid.Should().BeTrue();
    }

    private ExternalLoginCommandHandler CreateSut() =>
        new(
            _externalAuthService,
            _externalLoginRepo,
            _customerAccountRepo,
            _refreshTokenRepo,
            _jwtService,
            _pendingTickets,
            _unitOfWork,
            _localizer
        );

    private static CustomerAccount CreateActiveCustomerAccount(
        Guid tenantId,
        string email = "athlete@club.com"
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            Username = "athlete1",
            Email = email,
            PasswordHash = "hash",
            TenantId = tenantId,
            IsActive = true,
            IsAccountActivated = true,
            Tenant = new Tenant
            {
                Id = tenantId,
                Name = "Club A",
                Code = "CLUBA",
                IsActive = true,
            },
        };
}
