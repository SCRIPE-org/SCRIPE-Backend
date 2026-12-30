using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Identity.Application.Tests;

/// <summary>
/// Security regression tests for <see cref="VerifyCustomerAccount2FACommandHandler"/> and
/// <see cref="VerifyCustomerAccount2FACommandValidator"/> covering SEC-05 (lockout/suspension/active gates and
/// failed password/TOTP attempt counting) and SEC-01 passwordless customer account pending-ticket redemption.
/// </summary>
public sealed class VerifyCustomerAccount2FACommandHandlerTests
{
    private readonly ICustomerAccountRepository _customerAccountRepo =
        Substitute.For<ICustomerAccountRepository>();
    private readonly IRefreshTokenRepository _refreshTokenRepo =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly IJwtService _jwtService = Substitute.For<IJwtService>();
    private readonly ITfaService _tfaService = Substitute.For<ITfaService>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ITwoFactorPendingTicketService _pendingTickets =
        Substitute.For<ITwoFactorPendingTicketService>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    public VerifyCustomerAccount2FACommandHandlerTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _jwtService
            .GenerateCustomerAccountToken(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<Guid?>())
            .Returns("user-2fa-jwt");
        _jwtService.GenerateRefreshToken().Returns("user-2fa-refresh");
        _tfaService.HashCode(Arg.Any<string>()).Returns(ci => $"hash:{ci.Arg<string>()}");
        _tfaService.HashBackupCode(Arg.Any<string>()).Returns(ci => $"backup:{ci.Arg<string>()}");
    }

    [Fact]
    public async Task Handle_ShouldRejectLockedOutInactiveAndSuspendedCustomerAccounts_BeforeCheckingCredentials()
    {
        var customerAccount = Create2FaCustomerAccount();
        customerAccount.LockoutEnd = DateTime.UtcNow.AddMinutes(10);
        _customerAccountRepo
            .GetByUsernameOrEmailAsync(customerAccount.Username, Arg.Any<CancellationToken>())
            .Returns(customerAccount);

        var lockedResult = await CreateSut()
            .Handle(
                new VerifyCustomerAccount2FACommand(customerAccount.Username, "pw", "123456"),
                CancellationToken.None
            );
        lockedResult.IsSuccess.Should().BeFalse();
        lockedResult.Error.Code.Should().Be(ErrorCodes.AccountLocked);
        _passwordHasher.DidNotReceiveWithAnyArgs().Verify(default!, default!);

        // Inactive customer account
        customerAccount.LockoutEnd = null;
        customerAccount.IsActive = false;
        var inactiveResult = await CreateSut()
            .Handle(
                new VerifyCustomerAccount2FACommand(customerAccount.Username, "pw", "123456"),
                CancellationToken.None
            );
        inactiveResult.IsSuccess.Should().BeFalse();
        inactiveResult.Error.Code.Should().Be(ErrorCodes.AccountDeactivated);

        // Suspended tenant
        customerAccount.IsActive = true;
        customerAccount.Tenant.Suspend("Suspended");
        var suspendedResult = await CreateSut()
            .Handle(
                new VerifyCustomerAccount2FACommand(customerAccount.Username, "pw", "123456"),
                CancellationToken.None
            );
        suspendedResult.IsSuccess.Should().BeFalse();
        suspendedResult.Error.Code.Should().Be(ErrorCodes.AccountDeactivated);
    }

    [Fact]
    public async Task Handle_ShouldCountFailedPasswordAndTotpAttempts_AndApplyLockout()
    {
        var customerAccount = Create2FaCustomerAccount();
        customerAccount.FailedLoginAttempts = 2; // MaxFailedAttempts = 3 in test options
        _customerAccountRepo
            .GetByUsernameOrEmailAsync(customerAccount.Username, Arg.Any<CancellationToken>())
            .Returns(customerAccount);
        _passwordHasher.Verify("wrong-pw", customerAccount.PasswordHash).Returns(false);

        var badPwResult = await CreateSut(maxFailedAttempts: 3)
            .Handle(
                new VerifyCustomerAccount2FACommand(customerAccount.Username, "wrong-pw", "123456"),
                CancellationToken.None
            );

        badPwResult.IsSuccess.Should().BeFalse();
        badPwResult.Error.Code.Should().Be(ErrorCodes.InvalidCredentials);
        customerAccount.FailedLoginAttempts.Should().Be(3);
        customerAccount.LockoutEnd.Should().NotBeNull();
        customerAccount.LockoutEnd!.Value.Should().BeAfter(DateTime.UtcNow);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());

        // Reset and verify bad TOTP also increments & locks out
        customerAccount.FailedLoginAttempts = 2;
        customerAccount.LockoutEnd = null;
        _passwordHasher.Verify("good-pw", customerAccount.PasswordHash).Returns(true);
        _tfaService.VerifyCode(customerAccount.TwoFactorSecret!, "000000").Returns(false);

        var badTotpResult = await CreateSut(maxFailedAttempts: 3)
            .Handle(
                new VerifyCustomerAccount2FACommand(customerAccount.Username, "good-pw", "000000"),
                CancellationToken.None
            );

        badTotpResult.IsSuccess.Should().BeFalse();
        badTotpResult.Error.Code.Should().Be(ErrorCodes.TwoFactorInvalidCode);
        customerAccount.FailedLoginAttempts.Should().Be(3);
        customerAccount.LockoutEnd.Should().NotBeNull();
    }

    [Fact]
    public async Task Handle_PendingTicket_ShouldRejectUserTicketAndRedeemCustomerAccountTicketOnce()
    {
        var customerAccount = Create2FaCustomerAccount();

        // 1. The customer account flow must reject operational user tickets
        _pendingTickets
            .PeekAsync("operationalUser-ticket", Arg.Any<CancellationToken>())
            .Returns(
                new TwoFactorPendingTicket(
                    Guid.NewGuid(),
                    "oidc",
                    false,
                    0,
                    CustomerAccountId: null
                )
            );

        var crossAccount = await CreateSut()
            .Handle(
                new VerifyCustomerAccount2FACommand(
                    "",
                    null,
                    "123456",
                    TwoFactorPendingToken: "operationalUser-ticket"
                ),
                CancellationToken.None
            );
        crossAccount.IsSuccess.Should().BeFalse();
        crossAccount.Error.Code.Should().Be(ErrorCodes.InvalidToken);

        // 2. Password + pending token together MUST be rejected
        var mixed = await CreateSut()
            .Handle(
                new VerifyCustomerAccount2FACommand(
                    "",
                    "pw",
                    "123456",
                    TwoFactorPendingToken: "user-ticket"
                ),
                CancellationToken.None
            );
        mixed.IsSuccess.Should().BeFalse();
        mixed.Error.Code.Should().Be(ErrorCodes.ValidationFailed);

        // 3. Valid customer account ticket + wrong TOTP records failure on both account and ticket
        var ticket = new TwoFactorPendingTicket(
            Guid.Empty,
            "user:external:google",
            false,
            0,
            CustomerAccountId: customerAccount.Id
        );
        _pendingTickets.PeekAsync("user-ticket", Arg.Any<CancellationToken>()).Returns(ticket);
        _customerAccountRepo
            .GetByIdTrackedWithTenantAsync(customerAccount.Id, Arg.Any<CancellationToken>())
            .Returns(customerAccount);
        _tfaService.VerifyCode(customerAccount.TwoFactorSecret!, "999999").Returns(false);

        var wrongCode = await CreateSut()
            .Handle(
                new VerifyCustomerAccount2FACommand(
                    "",
                    null,
                    "999999",
                    TwoFactorPendingToken: "user-ticket"
                ),
                CancellationToken.None
            );
        wrongCode.IsSuccess.Should().BeFalse();
        customerAccount.FailedLoginAttempts.Should().Be(1);
        await _pendingTickets
            .Received(1)
            .RecordFailureAsync("user-ticket", Arg.Any<CancellationToken>());

        // 4. Valid customer account ticket + valid TOTP consumes ticket atomically and issues tokens
        _tfaService.VerifyCode(customerAccount.TwoFactorSecret!, "654321").Returns(true);
        _pendingTickets.ConsumeAsync("user-ticket", Arg.Any<CancellationToken>()).Returns(ticket);

        var ok = await CreateSut()
            .Handle(
                new VerifyCustomerAccount2FACommand(
                    "",
                    null,
                    "654321",
                    TwoFactorPendingToken: "user-ticket"
                ),
                CancellationToken.None
            );
        ok.IsSuccess.Should().BeTrue();
        ok.Value.AccessToken.Should().Be("user-2fa-jwt");
        customerAccount.FailedLoginAttempts.Should().Be(0);
        customerAccount.LastTwoFactorCodeUsed.Should().Be("hash:654321");
        await _pendingTickets.Received(1).ConsumeAsync("user-ticket", Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Validator_ShouldEnforceMutualExclusionOfPasswordAndPendingToken()
    {
        var validator = new VerifyCustomerAccount2FACommandValidator();

        validator
            .Validate(new VerifyCustomerAccount2FACommand("user", "pw", "123456"))
            .IsValid.Should()
            .BeTrue();
        validator
            .Validate(
                new VerifyCustomerAccount2FACommand(
                    "",
                    null,
                    "123456",
                    TwoFactorPendingToken: "tok"
                )
            )
            .IsValid.Should()
            .BeTrue();
        validator
            .Validate(
                new VerifyCustomerAccount2FACommand(
                    "",
                    "pw",
                    "123456",
                    TwoFactorPendingToken: "tok"
                )
            )
            .IsValid.Should()
            .BeFalse();
    }

    private VerifyCustomerAccount2FACommandHandler CreateSut(int maxFailedAttempts = 5) =>
        new(
            _customerAccountRepo,
            _refreshTokenRepo,
            _passwordHasher,
            _jwtService,
            _tfaService,
            _unitOfWork,
            _currentUser,
            Microsoft.Extensions.Options.Options.Create(
                new SecurityOptions { MaxFailedAttempts = maxFailedAttempts, LockoutMinutes = 15 }
            ),
            _pendingTickets,
            _localizer
        );

    private static CustomerAccount Create2FaCustomerAccount()
    {
        var tenantId = Guid.NewGuid();
        return new CustomerAccount
        {
            Id = Guid.NewGuid(),
            Username = "athlete2fa",
            Email = "athlete2fa@club.com",
            PasswordHash = "hashed-pw",
            TenantId = tenantId,
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "SECRET32",
            Tenant = new Tenant
            {
                Id = tenantId,
                Name = "Club",
                Code = "CLUB",
                IsActive = true,
            },
        };
    }
}
