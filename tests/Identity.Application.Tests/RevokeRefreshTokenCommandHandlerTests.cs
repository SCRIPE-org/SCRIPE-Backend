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
    private readonly IAdminPermissionCache _permissionCache =
        Substitute.For<IAdminPermissionCache>();
    private readonly IAccountRevocationCache _accountRevocationCache =
        Substitute.For<IAccountRevocationCache>();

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

        return new RevokeRefreshTokenCommandHandler(
            _refreshTokens,
            _unitOfWork,
            _permissionCache,
            _accountRevocationCache
        );
    }

    [Fact]
    public async Task Handle_AtomicallyRevokesThePresentedRefreshTokenOnLogout()
    {
        var adminId = Guid.NewGuid();
        var token = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            Token = "presented-refresh-token",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
        };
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
            .Received(1)
            .RevokeAllForAdminAsync(adminId, "User logged out", Arg.Any<CancellationToken>());
        _permissionCache.Received(1).InvalidateAdmin(adminId);
        await _accountRevocationCache
            .Received(1)
            .MarkRevokedAsync(adminId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RevokesExistingAccessTokensForUserLogout()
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
            .Returns(true);

        var result = await CreateHandler()
            .Handle(new RevokeRefreshTokenCommand(token.Token), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _refreshTokens
            .Received(1)
            .RevokeAllForUserAsync(userId, "User logged out", Arg.Any<CancellationToken>());
        await _accountRevocationCache
            .Received(1)
            .MarkRevokedAsync(userId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenAnotherRequestAlreadyRevokedToken_DoesNotRevokeNewerSessions()
    {
        var adminId = Guid.NewGuid();
        var token = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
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
            .RevokeAllForAdminAsync(default, default, default);
        _permissionCache.DidNotReceive().InvalidateAdmin(Arg.Any<Guid>());
        await _accountRevocationCache.DidNotReceiveWithAnyArgs().MarkRevokedAsync(default, default);
    }

    [Fact]
    public async Task Handle_WhenTokenWasAlreadyRevoked_RetriesOnlyItsPersistedCutoff()
    {
        var adminId = Guid.NewGuid();
        var token = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            Token = "presented-refresh-token",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            RevokedAt = DateTime.UtcNow.AddSeconds(-5),
            ReplacedByToken = "replacement-token-hash",
        };
        _refreshTokens.GetByTokenAsync(token.Token, Arg.Any<CancellationToken>()).Returns(token);
        _accountRevocationCache
            .IsTokenRevokedAsync(adminId, token.RevokedAt.Value, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await CreateHandler()
            .Handle(new RevokeRefreshTokenCommand(token.Token), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _refreshTokens
            .DidNotReceiveWithAnyArgs()
            .TryRevokeAsync(default, default!, default, default);
        await _accountRevocationCache
            .Received(1)
            .MarkRevokedAtAsync(adminId, token.RevokedAt.Value, Arg.Any<CancellationToken>());
        await _refreshTokens
            .DidNotReceiveWithAnyArgs()
            .RevokeAllForAdminAsync(default, default, default);
        _permissionCache.DidNotReceive().InvalidateAdmin(Arg.Any<Guid>());
    }

    [Fact]
    public async Task Handle_WhenConcurrentRefreshWinsLogoutRevokesReplacementSession()
    {
        var adminId = Guid.NewGuid();
        var token = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            Token = "presented-refresh-token",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
        };
        var rotatedToken = new RefreshToken
        {
            Id = token.Id,
            AdminId = adminId,
            Token = token.Token,
            ExpiresAt = token.ExpiresAt,
            RevokedAt = DateTime.UtcNow,
            ReplacedByToken = "replacement-token-hash",
        };

        _refreshTokens
            .GetByTokenAsync(token.Token, Arg.Any<CancellationToken>())
            .Returns(token, rotatedToken);
        _refreshTokens
            .TryRevokeAsync(token.Id, "User logged out", null, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await CreateHandler()
            .Handle(new RevokeRefreshTokenCommand(token.Token), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _refreshTokens
            .Received(1)
            .RevokeAllForAdminAsync(adminId, "User logged out", Arg.Any<CancellationToken>());
        await _accountRevocationCache
            .Received(1)
            .MarkRevokedAsync(adminId, Arg.Any<CancellationToken>());
        _permissionCache.Received(1).InvalidateAdmin(adminId);
    }

    [Fact]
    public async Task Handle_WhenAccountCutoffWriteFails_DoesNotReportLogoutSuccess()
    {
        var adminId = Guid.NewGuid();
        var token = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            Token = "presented-refresh-token",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
        };
        _refreshTokens.GetByTokenAsync(token.Token, Arg.Any<CancellationToken>()).Returns(token);
        _refreshTokens
            .TryRevokeAsync(token.Id, "User logged out", null, Arg.Any<CancellationToken>())
            .Returns(true);
        _accountRevocationCache
            .MarkRevokedAsync(adminId, Arg.Any<CancellationToken>())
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
        var adminId = Guid.NewGuid();
        var token = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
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
            .RevokeAllForAdminAsync(default, default, default);
        await _accountRevocationCache.DidNotReceiveWithAnyArgs().MarkRevokedAsync(default, default);
        _permissionCache.DidNotReceive().InvalidateAdmin(Arg.Any<Guid>());
    }

    [Fact]
    public async Task Handle_WhenOldRotatedLogoutTokenIsReplayedAfterFreshLogin_DoesNotRevokeNewerSessions()
    {
        var adminId = Guid.NewGuid();
        var token = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            Token = "old-logout-refresh-token",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            RevokedAt = DateTime.UtcNow.AddMinutes(-10),
            ReplacedByToken = "replacement-token-hash",
        };
        _refreshTokens.GetByTokenAsync(token.Token, Arg.Any<CancellationToken>()).Returns(token);
        _accountRevocationCache
            .IsTokenRevokedAsync(adminId, token.RevokedAt.Value, Arg.Any<CancellationToken>())
            .Returns(true);

        var result = await CreateHandler()
            .Handle(new RevokeRefreshTokenCommand(token.Token), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _refreshTokens
            .DidNotReceiveWithAnyArgs()
            .TryRevokeAsync(default, default!, default, default);
        await _refreshTokens
            .DidNotReceiveWithAnyArgs()
            .RevokeAllForAdminAsync(default, default, default);
        await _accountRevocationCache.DidNotReceiveWithAnyArgs().MarkRevokedAsync(default, default);
        await _accountRevocationCache
            .DidNotReceiveWithAnyArgs()
            .MarkRevokedAtAsync(default, default, default);
        _permissionCache.DidNotReceive().InvalidateAdmin(Arg.Any<Guid>());
    }
}
