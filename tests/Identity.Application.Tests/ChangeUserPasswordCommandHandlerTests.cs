using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.User;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

public sealed class ChangeUserPasswordCommandHandlerTests
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly ITfaService _tfaService = Substitute.For<ITfaService>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IDataScopeService _dataScopeService = Substitute.For<IDataScopeService>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();
    private readonly IRefreshTokenRepository _refreshTokenRepository =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IAccountRevocationCache _revocationCache =
        Substitute.For<IAccountRevocationCache>();
    private readonly IAuditHubSubscriptionRegistry _auditHubSubscriptions =
        Substitute.For<IAuditHubSubscriptionRegistry>();
    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();
    private readonly ILogger<ChangeUserPasswordCommandHandler> _logger = Substitute.For<
        ILogger<ChangeUserPasswordCommandHandler>
    >();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

    private readonly ChangeUserPasswordCommandHandler _handler;
    private readonly Guid _userId = Guid.NewGuid();
    private const string EncryptedId = "encrypted-user-id";

    public ChangeUserPasswordCommandHandlerTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _currentUser.Id.Returns(_userId);
        _idEncryption.TryDecrypt(EncryptedId).Returns(_userId);
        _handler = new ChangeUserPasswordCommandHandler(
            _userRepository,
            _idEncryption,
            _passwordHasher,
            _tfaService,
            _unitOfWork,
            _dataScopeService,
            _auditService,
            _refreshTokenRepository,
            _revocationCache,
            _auditHubSubscriptions,
            _emailSender,
            _logger,
            _localizer,
            _currentUser
        );
    }

    /// <summary>
    /// Regression test for SF-6: self-service password change already revokes all refresh
    /// tokens (OWASP ASVS V3.3.3) but was never marking the account in the revocation cache —
    /// so the caller's own still-valid access token survived until natural expiry instead of
    /// being rejected on its next request, mirroring the fix already applied to
    /// RevokeSessionCommandHandler / RevokeAllSessionsCommandHandler.
    /// </summary>
    [Fact]
    public async Task Handle_ShouldRevokeAllSessions_AndMarkAccountRevoked_OnSuccessfulChange()
    {
        var user = new global::Identity.Domain.Entities.User
        {
            Id = _userId,
            Username = "someuser",
            Email = "someadmin@example.test",
            PasswordHash = "old-hash",
            IsActive = true,
            IsAccountActivated = true,
        };
        _userRepository.GetWithRolesAsync(_userId, Arg.Any<CancellationToken>()).Returns(user);
        _passwordHasher.Verify("CurrentPassword@123", "old-hash").Returns(true);
        _passwordHasher.Hash("NewPassword@123").Returns("new-hash");

        var result = await _handler.Handle(
            new ChangeUserPasswordCommand(EncryptedId, "CurrentPassword@123", "NewPassword@123"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        user.PasswordHash.Should().Be("new-hash");

        await _refreshTokenRepository
            .Received(1)
            .RevokeAllForUserAsync(_userId, Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _revocationCache.Received(1).MarkRevokedAsync(_userId);
        _auditHubSubscriptions.Received(1).RequestUserRevocation(_userId);
    }

    [Fact]
    public async Task Handle_ShouldRevokeAuditSubscriptions_WhenCutoffCacheFailsAfterPasswordChangeIsSaved()
    {
        var user = new global::Identity.Domain.Entities.User
        {
            Id = _userId,
            Username = "user",
            Email = "admin@example.com",
            PasswordHash = "old-hash",
            IsActive = true,
            IsAccountActivated = true,
        };
        _userRepository.GetWithRolesAsync(_userId, Arg.Any<CancellationToken>()).Returns(user);
        _passwordHasher.Verify("CurrentPassword@123", "old-hash").Returns(true);
        _passwordHasher.Hash("NewPassword@123").Returns("new-hash");
        _revocationCache
            .MarkRevokedAsync(_userId, Arg.Any<CancellationToken>())
            .Returns(
                Task.FromException<DateTimeOffset>(
                    new InvalidOperationException("Cache unavailable")
                )
            );

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _handler.Handle(
                new ChangeUserPasswordCommand(
                    EncryptedId,
                    "CurrentPassword@123",
                    "NewPassword@123"
                ),
                CancellationToken.None
            )
        );

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        _auditHubSubscriptions.Received(1).RequestUserRevocation(_userId);
    }

    [Fact]
    public async Task Handle_ShouldNotRevokeSessions_WhenCurrentPasswordIsWrong()
    {
        var user = new global::Identity.Domain.Entities.User
        {
            Id = _userId,
            Username = "someuser",
            Email = "someadmin@example.test",
            PasswordHash = "old-hash",
            IsActive = true,
            IsAccountActivated = true,
        };
        _userRepository.GetWithRolesAsync(_userId, Arg.Any<CancellationToken>()).Returns(user);
        _passwordHasher.Verify("WrongPassword", "old-hash").Returns(false);

        var result = await _handler.Handle(
            new ChangeUserPasswordCommand(EncryptedId, "WrongPassword", "NewPassword@123"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await _refreshTokenRepository
            .DidNotReceiveWithAnyArgs()
            .RevokeAllForUserAsync(default, default, default);
        await _revocationCache.DidNotReceiveWithAnyArgs().MarkRevokedAsync(default);
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenTargetIdIsNotCaller()
    {
        var otherUserEncryptedId = "encrypted-other-user-id";
        var otherUserId = Guid.NewGuid();
        _idEncryption.TryDecrypt(otherUserEncryptedId).Returns(otherUserId);

        var result = await _handler.Handle(
            new ChangeUserPasswordCommand(
                otherUserEncryptedId,
                "CurrentPassword@123",
                "NewPassword@123"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await _userRepository.DidNotReceiveWithAnyArgs().GetWithRolesAsync(default, default);
        await _revocationCache.DidNotReceiveWithAnyArgs().MarkRevokedAsync(default);
    }
}
