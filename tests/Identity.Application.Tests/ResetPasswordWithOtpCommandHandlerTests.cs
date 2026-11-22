using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

public sealed class ResetPasswordWithOtpCommandHandlerTests
{
    private readonly IOtpService _otpService = Substitute.For<IOtpService>();
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IRefreshTokenRepository _refreshTokenRepository =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IAccountRevocationCache _revocationCache =
        Substitute.For<IAccountRevocationCache>();
    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();
    private readonly ILogger<ResetPasswordWithOtpCommandHandler> _logger = Substitute.For<
        ILogger<ResetPasswordWithOtpCommandHandler>
    >();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private readonly ResetPasswordWithOtpCommandHandler _handler;

    public ResetPasswordWithOtpCommandHandlerTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _handler = new ResetPasswordWithOtpCommandHandler(
            _otpService,
            _userRepository,
            _passwordHasher,
            _unitOfWork,
            _refreshTokenRepository,
            _revocationCache,
            _emailSender,
            _logger,
            _localizer
        );
    }

    /// <summary>
    /// Regression test for SF-4: a successful password reset via OTP must revoke all of the
    /// user's existing sessions (OWASP ASVS V3.3.3) — mirroring
    /// AdminResetPasswordWithOtpCommandHandler — and must mark the account in the revocation
    /// cache so any already-issued access token is rejected on its very next request too, not
    /// just future refreshes.
    /// </summary>
    [Fact]
    public async Task Handle_ShouldRevokeAllSessions_AndMarkAccountRevoked_OnSuccessfulReset()
    {
        var userId = Guid.NewGuid();
        var user = new User
        {
            Id = userId,
            Username = "someuser",
            Email = "someuser@example.test",
            PasswordHash = "old-hash",
            FailedLoginAttempts = 3,
            LockoutEnd = DateTime.UtcNow.AddMinutes(10),
        };
        _otpService
            .VerifyOtpAsync(
                "someuser@example.test",
                "123456",
                OtpPurpose.PasswordReset,
                Arg.Any<CancellationToken>()
            )
            .Returns(new OtpVerificationResult(true));
        _userRepository
            .GetByEmailAsync("someuser@example.test", ct: Arg.Any<CancellationToken>())
            .Returns(user);
        _passwordHasher.Hash("NewPassword@123").Returns("new-hash");

        var result = await _handler.Handle(
            new ResetPasswordWithOtpCommand("someuser@example.test", "123456", "NewPassword@123"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        user.PasswordHash.Should().Be("new-hash");
        user.FailedLoginAttempts.Should().Be(0);
        user.LockoutEnd.Should().BeNull();

        await _refreshTokenRepository
            .Received(1)
            .RevokeAllForUserAsync(userId, Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _revocationCache.Received(1).MarkRevokedAsync(userId);
    }

    [Fact]
    public async Task Handle_ShouldNotRevokeSessions_WhenOtpIsInvalid()
    {
        _otpService
            .VerifyOtpAsync(
                "bad@example.test",
                "000000",
                OtpPurpose.PasswordReset,
                Arg.Any<CancellationToken>()
            )
            .Returns(new OtpVerificationResult(false));

        var result = await _handler.Handle(
            new ResetPasswordWithOtpCommand("bad@example.test", "000000", "NewPassword@123"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await _refreshTokenRepository
            .DidNotReceiveWithAnyArgs()
            .RevokeAllForUserAsync(default, default, default);
        await _revocationCache.DidNotReceiveWithAnyArgs().MarkRevokedAsync(default);
    }
}
