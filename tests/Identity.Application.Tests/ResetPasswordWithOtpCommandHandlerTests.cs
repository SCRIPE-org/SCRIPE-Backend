using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

public sealed class ResetPasswordWithOtpCommandHandlerTests
{
    private readonly IOtpService _otpService = Substitute.For<IOtpService>();
    private readonly ICustomerAccountRepository _customerAccountRepository =
        Substitute.For<ICustomerAccountRepository>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IRefreshTokenRepository _refreshTokenRepository =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IAccountRevocationCache _revocationCache =
        Substitute.For<IAccountRevocationCache>();
    private readonly IAuditService _audit = Substitute.For<IAuditService>();
    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private readonly ResetPasswordWithOtpCommandHandler _handler;

    public ResetPasswordWithOtpCommandHandlerTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        var passwordValidator = Substitute.For<ITenantPasswordValidator>();
        passwordValidator
            .ValidateAsync(
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<PasswordValidationContext?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());
        passwordValidator
            .ValidateAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var policyService = Substitute.For<ISecurityPolicyService>();
        policyService
            .GetPasswordPolicyAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new PasswordPolicyDto(8, 128, true, false, true, false, null, 0, false));

        var mutationService = new PasswordMutationService(
            _passwordHasher,
            passwordValidator,
            policyService,
            Substitute.For<IPasswordHistoryRepository>(),
            Substitute.For<IUserRepository>(),
            _customerAccountRepository,
            _refreshTokenRepository,
            _unitOfWork,
            _revocationCache,
            Substitute.For<IAuditHubSubscriptionRegistry>(),
            _audit,
            _emailSender,
            Substitute.For<ICurrentUser>(),
            _localizer,
            NullLogger<PasswordMutationService>.Instance
        );

        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result>>>()(ci.Arg<CancellationToken>())
            );

        _handler = new ResetPasswordWithOtpCommandHandler(
            _otpService,
            _customerAccountRepository,
            mutationService,
            _unitOfWork,
            _localizer
        );
    }

    /// <summary>
    /// Regression test for SF-4: a successful password reset via OTP must revoke all of the
    /// user's existing sessions (OWASP ASVS V3.3.3) — mirroring
    /// UserResetPasswordWithOtpCommandHandler — and must mark the account in the revocation
    /// cache so any already-issued access token is rejected on its very next request too, not
    /// just future refreshes.
    /// </summary>
    [Fact]
    public async Task Handle_ShouldRevokeAllSessions_AndMarkAccountRevoked_OnSuccessfulReset()
    {
        var customerAccountId = Guid.NewGuid();
        var otpId = Guid.NewGuid();
        var customerAccount = new CustomerAccount
        {
            Id = customerAccountId,
            Username = "someuser",
            Email = "someuser@example.test",
            PasswordHash = "old-hash",
            FailedLoginAttempts = 3,
            LockoutEnd = DateTime.UtcNow.AddMinutes(10),
        };
        _otpService
            .PeekOtpAsync(
                "someuser@example.test",
                "123456",
                OtpPurpose.PasswordReset,
                Arg.Any<CancellationToken>()
            )
            .Returns(new OtpVerificationResult(true, OtpId: otpId));
        _otpService
            .ConsumeByIdAsync(
                otpId,
                "someuser@example.test",
                OtpPurpose.PasswordReset,
                "123456",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _customerAccountRepository
            .GetByEmailForPasswordResetAsync(
                "someuser@example.test",
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(customerAccount);
        _passwordHasher.Hash("NewPassword@123").Returns("new-hash");

        var result = await _handler.Handle(
            new ResetPasswordWithOtpCommand("someuser@example.test", "123456", "NewPassword@123"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        customerAccount.PasswordHash.Should().Be("new-hash");
        customerAccount.FailedLoginAttempts.Should().Be(0);
        customerAccount.LockoutEnd.Should().BeNull();

        await _refreshTokenRepository
            .Received(1)
            .RevokeAllForCustomerAccountAsync(
                customerAccountId,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _revocationCache.Received(1).MarkRevokedAsync(customerAccountId);
        await _audit
            .Received(1)
            .LogSecurityEventAsync(
                Core.Domain.Entities.AuditEventTypes.PasswordReset,
                Arg.Is<string>(json =>
                    CustomerAccountAuditDetails.Identifies(json, customerAccountId)
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldNotRevokeSessions_WhenOtpIsInvalid()
    {
        _otpService
            .PeekOtpAsync(
                "bad@example.test",
                "000000",
                OtpPurpose.PasswordReset,
                Arg.Any<CancellationToken>()
            )
            .Returns(new OtpVerificationResult(false));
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
            .RevokeAllForCustomerAccountAsync(default, default, default);
        await _revocationCache.DidNotReceiveWithAnyArgs().MarkRevokedAsync(default);
    }
}
