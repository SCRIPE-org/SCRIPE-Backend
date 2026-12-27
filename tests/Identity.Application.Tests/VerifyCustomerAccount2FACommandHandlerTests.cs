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
/// failed password/TOTP attempt counting) and SEC-01 passwordless user pending-ticket redemption.
/// </summary>
public sealed class VerifyCustomerAccount2FACommandHandlerTests
{
    private readonly ICustomerAccountRepository _userRepo =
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
    public async Task Handle_ShouldRejectLockedOutInactiveAndSuspendedUsers_BeforeCheckingCredentials()
    {
        var user = Create2FaUser();
        user.LockoutEnd = DateTime.UtcNow.AddMinutes(10);
        _userRepo
            .GetByUsernameOrEmailAsync(user.Username, Arg.Any<CancellationToken>())
            .Returns(user);

        var lockedResult = await CreateSut()
            .Handle(
                new VerifyCustomerAccount2FACommand(user.Username, "pw", "123456"),
                CancellationToken.None
            );
        lockedResult.IsSuccess.Should().BeFalse();
        lockedResult.Error.Code.Should().Be(ErrorCodes.AccountLocked);
        _passwordHasher.DidNotReceiveWithAnyArgs().Verify(default!, default!);

        // Inactive user
        user.LockoutEnd = null;
        user.IsActive = false;
        var inactiveResult = await CreateSut()
            .Handle(
                new VerifyCustomerAccount2FACommand(user.Username, "pw", "123456"),
                CancellationToken.None
            );
        inactiveResult.IsSuccess.Should().BeFalse();
        inactiveResult.Error.Code.Should().Be(ErrorCodes.AccountDeactivated);

        // Suspended tenant
        user.IsActive = true;
        user.Tenant.Suspend("Suspended");
        var suspendedResult = await CreateSut()
            .Handle(
                new VerifyCustomerAccount2FACommand(user.Username, "pw", "123456"),
                CancellationToken.None
            );
        suspendedResult.IsSuccess.Should().BeFalse();
        suspendedResult.Error.Code.Should().Be(ErrorCodes.AccountDeactivated);
    }

    [Fact]
    public async Task Handle_ShouldCountFailedPasswordAndTotpAttempts_AndApplyLockout()
    {
        var user = Create2FaUser();
        user.FailedLoginAttempts = 2; // MaxFailedAttempts = 3 in test options
        _userRepo
            .GetByUsernameOrEmailAsync(user.Username, Arg.Any<CancellationToken>())
            .Returns(user);
        _passwordHasher.Verify("wrong-pw", user.PasswordHash).Returns(false);

        var badPwResult = await CreateSut(maxFailedAttempts: 3)
            .Handle(
                new VerifyCustomerAccount2FACommand(user.Username, "wrong-pw", "123456"),
                CancellationToken.None
            );

        badPwResult.IsSuccess.Should().BeFalse();
        badPwResult.Error.Code.Should().Be(ErrorCodes.InvalidCredentials);
        user.FailedLoginAttempts.Should().Be(3);
        user.LockoutEnd.Should().NotBeNull();
        user.LockoutEnd!.Value.Should().BeAfter(DateTime.UtcNow);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());

        // Reset and verify bad TOTP also increments & locks out
        user.FailedLoginAttempts = 2;
        user.LockoutEnd = null;
        _passwordHasher.Verify("good-pw", user.PasswordHash).Returns(true);
        _tfaService.VerifyCode(user.TwoFactorSecret!, "000000").Returns(false);

        var badTotpResult = await CreateSut(maxFailedAttempts: 3)
            .Handle(
                new VerifyCustomerAccount2FACommand(user.Username, "good-pw", "000000"),
                CancellationToken.None
            );

        badTotpResult.IsSuccess.Should().BeFalse();
        badTotpResult.Error.Code.Should().Be(ErrorCodes.TwoFactorInvalidCode);
        user.FailedLoginAttempts.Should().Be(3);
        user.LockoutEnd.Should().NotBeNull();
    }

    [Fact]
    public async Task Handle_PendingTicket_ShouldRejectUserTicketAndRedeemUserTicketOnce()
    {
        var user = Create2FaUser();

        // 1. User ticket MUST be rejected by user redemption path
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

        // 3. Valid user ticket + wrong TOTP records failure on both user and ticket
        var ticket = new TwoFactorPendingTicket(
            Guid.Empty,
            "user:external:google",
            false,
            0,
            CustomerAccountId: user.Id
        );
        _pendingTickets.PeekAsync("user-ticket", Arg.Any<CancellationToken>()).Returns(ticket);
        _userRepo
            .GetByIdTrackedWithTenantAsync(user.Id, Arg.Any<CancellationToken>())
            .Returns(user);
        _tfaService.VerifyCode(user.TwoFactorSecret!, "999999").Returns(false);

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
        user.FailedLoginAttempts.Should().Be(1);
        await _pendingTickets
            .Received(1)
            .RecordFailureAsync("user-ticket", Arg.Any<CancellationToken>());

        // 4. Valid user ticket + valid TOTP consumes ticket atomically and issues tokens
        _tfaService.VerifyCode(user.TwoFactorSecret!, "654321").Returns(true);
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
        user.FailedLoginAttempts.Should().Be(0);
        user.LastTwoFactorCodeUsed.Should().Be("hash:654321");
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
            _userRepo,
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

    private static CustomerAccount Create2FaUser()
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
