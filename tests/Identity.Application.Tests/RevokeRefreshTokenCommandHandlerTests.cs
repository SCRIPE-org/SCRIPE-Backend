using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class RevokeRefreshTokenCommandHandlerTests
{
    private readonly IRefreshTokenRepository _refreshTokens =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IUserPermissionCache _permissionCache = Substitute.For<IUserPermissionCache>();
    private readonly IAccountRevocationCache _accountRevocationCache =
        Substitute.For<IAccountRevocationCache>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IJwtService _jwtService = Substitute.For<IJwtService>();

    private RevokeRefreshTokenCommandHandler CreateHandler()
    {
        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
                call.Arg<Func<CancellationToken, Task<bool>>>()(call.Arg<CancellationToken>())
            );
        _jwtService.ExpiryMinutes.Returns(30);

        return new RevokeRefreshTokenCommandHandler(
            _refreshTokens,
            _unitOfWork,
            _permissionCache,
            _accountRevocationCache,
            _currentUser,
            _jwtService
        );
    }

    [Fact]
    public async Task Handle_AtomicallyRevokesOnlyThePresentedRefreshTokenOnUserLogout_PreservingOtherDevices()
    {
        var userId = Guid.NewGuid();
        var token = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Token = "presented-refresh-token",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
        };
        _currentUser.Id.Returns(userId);
        _currentUser.GetClaim("jti").Returns("device-a-jti");
        _refreshTokens.GetByTokenAsync(token.Token, Arg.Any<CancellationToken>()).Returns(token);
        _refreshTokens
            .TryRevokeAsync(token.Id, "User logged out", null, Arg.Any<CancellationToken>())
            .Returns(true);

        var result = await CreateHandler()
            .Handle(new RevokeRefreshTokenCommand(token.Token), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _refreshTokens
            .Received(1)
            .TryRevokeAsync(token.Id, "User logged out", null, Arg.Any<CancellationToken>());
        await _refreshTokens
            .DidNotReceiveWithAnyArgs()
            .RevokeAllForUserAsync(default, default, default);
        _permissionCache.Received(1).InvalidateUser(userId);
        await _accountRevocationCache.DidNotReceiveWithAnyArgs().MarkRevokedAsync(default, default);
        await _accountRevocationCache
            .Received(1)
            .MarkJtiRevokedAsync(
                "device-a-jti",
                TimeSpan.FromMinutes(30),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_RevokesOnlyPresentedRefreshTokenAndDeviceJti_ForCustomerAccountLogout()
    {
        var customerAccountId = Guid.NewGuid();
        var token = new RefreshToken
        {
            Id = Guid.NewGuid(),
            CustomerAccountId = customerAccountId,
            Token = "presented-refresh-token",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
        };
        _currentUser.Id.Returns(customerAccountId);
        _currentUser.GetClaim("jti").Returns("user-device-a-jti");
        _refreshTokens.GetByTokenAsync(token.Token, Arg.Any<CancellationToken>()).Returns(token);
        _refreshTokens
            .TryRevokeAsync(token.Id, "User logged out", null, Arg.Any<CancellationToken>())
            .Returns(true);

        var result = await CreateHandler()
            .Handle(new RevokeRefreshTokenCommand(token.Token), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _refreshTokens
            .Received(1)
            .TryRevokeAsync(token.Id, "User logged out", null, Arg.Any<CancellationToken>());
        await _refreshTokens
            .DidNotReceiveWithAnyArgs()
            .RevokeAllForCustomerAccountAsync(default, default, default);
        await _accountRevocationCache.DidNotReceiveWithAnyArgs().MarkRevokedAsync(default, default);
        await _accountRevocationCache
            .Received(1)
            .MarkJtiRevokedAsync(
                "user-device-a-jti",
                TimeSpan.FromMinutes(30),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_WhenAnotherRequestAlreadyRevokedToken_DoesNotRevokeNewerSessions()
    {
        var userId = Guid.NewGuid();
        var token = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Token = "presented-refresh-token",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
        };
        _refreshTokens.GetByTokenAsync(token.Token, Arg.Any<CancellationToken>()).Returns(token);
        _refreshTokens
            .TryRevokeAsync(token.Id, "User logged out", null, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await CreateHandler()
            .Handle(new RevokeRefreshTokenCommand(token.Token), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _refreshTokens
            .Received(1)
            .TryRevokeAsync(token.Id, "User logged out", null, Arg.Any<CancellationToken>());
        await _refreshTokens
            .DidNotReceiveWithAnyArgs()
            .RevokeAllForUserAsync(default, default, default);
        _permissionCache.DidNotReceive().InvalidateUser(Arg.Any<Guid>());
        await _accountRevocationCache.DidNotReceiveWithAnyArgs().MarkRevokedAsync(default, default);
    }

    [Fact]
    public async Task Handle_WhenTokenWasAlreadyRevoked_IsIdempotentWithoutAccountWideRevocation()
    {
        var userId = Guid.NewGuid();
        var token = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Token = "presented-refresh-token",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            RevokedAt = DateTime.UtcNow.AddSeconds(-5),
            ReplacedByToken = "replacement-token-hash",
        };
        _refreshTokens.GetByTokenAsync(token.Token, Arg.Any<CancellationToken>()).Returns(token);

        var result = await CreateHandler()
            .Handle(new RevokeRefreshTokenCommand(token.Token), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _refreshTokens
            .DidNotReceiveWithAnyArgs()
            .TryRevokeAsync(default, default!, default, default);
        await _accountRevocationCache.DidNotReceiveWithAnyArgs().MarkRevokedAsync(default, default);
        await _accountRevocationCache
            .DidNotReceiveWithAnyArgs()
            .MarkRevokedAtAsync(default, default, default);
        await _refreshTokens
            .DidNotReceiveWithAnyArgs()
            .RevokeAllForUserAsync(default, default, default);
        _permissionCache.DidNotReceive().InvalidateUser(Arg.Any<Guid>());
    }

    [Fact]
    public async Task Handle_WhenConcurrentRefreshWinsLogoutRevokesOnlyReplacementChain()
    {
        var userId = Guid.NewGuid();
        var token = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Token = "presented-refresh-token",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
        };
        var replacement = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Token = "replacement-token-hash",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
        };
        var rotatedToken = new RefreshToken
        {
            Id = token.Id,
            UserId = userId,
            Token = token.Token,
            ExpiresAt = token.ExpiresAt,
            RevokedAt = DateTime.UtcNow,
            ReplacedByToken = "replacement-token-hash",
        };

        _refreshTokens
            .GetByTokenAsync(token.Token, Arg.Any<CancellationToken>())
            .Returns(token, rotatedToken);
        _refreshTokens
            .GetByTokenAsync("replacement-token-hash", Arg.Any<CancellationToken>())
            .Returns(replacement);
        _refreshTokens
            .TryRevokeAsync(token.Id, "User logged out", null, Arg.Any<CancellationToken>())
            .Returns(false);
        _refreshTokens
            .TryRevokeAsync(replacement.Id, "User logged out", null, Arg.Any<CancellationToken>())
            .Returns(true);

        var result = await CreateHandler()
            .Handle(new RevokeRefreshTokenCommand(token.Token), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _refreshTokens
            .Received(1)
            .TryRevokeAsync(replacement.Id, "User logged out", null, Arg.Any<CancellationToken>());
        await _refreshTokens
            .DidNotReceiveWithAnyArgs()
            .RevokeAllForUserAsync(default, default, default);
        await _accountRevocationCache.DidNotReceiveWithAnyArgs().MarkRevokedAsync(default, default);
        _permissionCache.Received(1).InvalidateUser(userId);
    }

    [Fact]
    public async Task Handle_WhenDeviceJtiBlacklistWriteFails_DoesNotReportLogoutSuccess()
    {
        var userId = Guid.NewGuid();
        var token = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Token = "presented-refresh-token",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
        };
        _currentUser.Id.Returns(userId);
        _currentUser.GetClaim("jti").Returns("device-a-jti");
        _refreshTokens.GetByTokenAsync(token.Token, Arg.Any<CancellationToken>()).Returns(token);
        _refreshTokens
            .TryRevokeAsync(token.Id, "User logged out", null, Arg.Any<CancellationToken>())
            .Returns(true);
        _accountRevocationCache
            .MarkJtiRevokedAsync("device-a-jti", Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(
                Task.FromException(new InvalidOperationException("revocation store unavailable"))
            );

        var act = () =>
            CreateHandler()
                .Handle(new RevokeRefreshTokenCommand(token.Token), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Handle_WhenExpiredTokenCannotBeRevoked_DoesNotRevokeNewerSessions()
    {
        var userId = Guid.NewGuid();
        var token = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Token = "expired-refresh-token",
            ExpiresAt = DateTime.UtcNow.AddDays(-1),
        };
        _refreshTokens.GetByTokenAsync(token.Token, Arg.Any<CancellationToken>()).Returns(token);
        _refreshTokens
            .TryRevokeAsync(token.Id, "User logged out", null, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await CreateHandler()
            .Handle(new RevokeRefreshTokenCommand(token.Token), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _refreshTokens
            .Received(1)
            .TryRevokeAsync(token.Id, "User logged out", null, Arg.Any<CancellationToken>());
        await _refreshTokens
            .DidNotReceiveWithAnyArgs()
            .RevokeAllForUserAsync(default, default, default);
        await _accountRevocationCache.DidNotReceiveWithAnyArgs().MarkRevokedAsync(default, default);
        _permissionCache.DidNotReceive().InvalidateUser(Arg.Any<Guid>());
    }

    [Fact]
    public async Task Handle_WhenOldRotatedLogoutTokenIsReplayedAfterFreshLogin_DoesNotRevokeNewerSessions()
    {
        var userId = Guid.NewGuid();
        var token = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Token = "old-logout-refresh-token",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            RevokedAt = DateTime.UtcNow.AddMinutes(-10),
            ReplacedByToken = "replacement-token-hash",
        };
        _refreshTokens.GetByTokenAsync(token.Token, Arg.Any<CancellationToken>()).Returns(token);
        _accountRevocationCache
            .IsTokenRevokedAsync(userId, token.RevokedAt.Value, Arg.Any<CancellationToken>())
            .Returns(true);

        var result = await CreateHandler()
            .Handle(new RevokeRefreshTokenCommand(token.Token), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _refreshTokens
            .DidNotReceiveWithAnyArgs()
            .TryRevokeAsync(default, default!, default, default);
        await _refreshTokens
            .DidNotReceiveWithAnyArgs()
            .RevokeAllForUserAsync(default, default, default);
        await _accountRevocationCache.DidNotReceiveWithAnyArgs().MarkRevokedAsync(default, default);
        await _accountRevocationCache
            .DidNotReceiveWithAnyArgs()
            .MarkRevokedAtAsync(default, default, default);
        _permissionCache.DidNotReceive().InvalidateUser(Arg.Any<Guid>());
    }
}
