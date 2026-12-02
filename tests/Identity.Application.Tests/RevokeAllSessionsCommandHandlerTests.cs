using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class RevokeAllSessionsCommandHandlerTests
{
    private readonly IRefreshTokenRepository _tokenRepository =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();
    private readonly IAccountRevocationCache _revocationCache =
        Substitute.For<IAccountRevocationCache>();
    private readonly IAuditHubSubscriptionRegistry _auditHubSubscriptions =
        Substitute.For<IAuditHubSubscriptionRegistry>();
    private readonly RevokeAllSessionsCommandHandler _handler;
    private readonly Guid _adminId = Guid.NewGuid();

    public RevokeAllSessionsCommandHandlerTests()
    {
        _handler = new RevokeAllSessionsCommandHandler(
            _tokenRepository,
            _unitOfWork,
            _auditService,
            _revocationCache,
            _auditHubSubscriptions
        );
    }

    /// <summary>
    /// Regression test for SF-6: revoking all other sessions must also mark the account so any
    /// access token those other devices already hold is rejected on its next request, not just
    /// prevented from refreshing later. This is the same fix RevokeSessionCommandHandler already
    /// has for a single session — "revoke all" must not be the one path left unwired.
    /// </summary>
    [Fact]
    public async Task Handle_ShouldMarkTheAccountRevoked_WhenOtherSessionsAreSuccessfullyRevoked()
    {
        var currentToken = "current-refresh-token";
        var activeSessions = new List<RefreshToken>
        {
            new()
            {
                Id = Guid.NewGuid(),
                AdminId = _adminId,
                Token = "other-device-token",
                ExpiresAt = DateTime.UtcNow.AddDays(1),
            },
        };
        _tokenRepository
            .GetActiveByAdminIdAsync(_adminId, Arg.Any<CancellationToken>())
            .Returns(activeSessions);

        var result = await _handler.Handle(
            new RevokeAllSessionsCommand(_adminId, currentToken),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);
        await _tokenRepository
            .Received(1)
            .RevokeAllExceptAsync(
                _adminId,
                currentToken,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
        await _revocationCache.Received(1).MarkRevokedAsync(_adminId);
        _auditHubSubscriptions.Received(1).RequestAdminRevocation(_adminId);
    }

    [Fact]
    public async Task Handle_ShouldNotMarkRevoked_WhenThereAreNoOtherSessionsToRevoke()
    {
        var currentToken = "current-refresh-token";
        var bytes = System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(currentToken)
        );
        var currentTokenHash = Convert.ToHexString(bytes).ToLowerInvariant();
        var activeSessions = new List<RefreshToken>
        {
            new()
            {
                Id = Guid.NewGuid(),
                AdminId = _adminId,
                Token = currentTokenHash,
                ExpiresAt = DateTime.UtcNow.AddDays(1),
            },
        };
        _tokenRepository
            .GetActiveByAdminIdAsync(_adminId, Arg.Any<CancellationToken>())
            .Returns(activeSessions);

        var result = await _handler.Handle(
            new RevokeAllSessionsCommand(_adminId, currentToken),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        await _tokenRepository
            .DidNotReceiveWithAnyArgs()
            .RevokeAllExceptAsync(default, default!, default!, default);
        await _revocationCache.DidNotReceiveWithAnyArgs().MarkRevokedAsync(default);
        _auditHubSubscriptions.DidNotReceiveWithAnyArgs().RequestAdminRevocation(default);
    }

    [Fact]
    public async Task Handle_ShouldRevokeAuditSubscriptions_WhenCutoffCacheFailsAfterSessionCommit()
    {
        _tokenRepository
            .GetActiveByAdminIdAsync(_adminId, Arg.Any<CancellationToken>())
            .Returns(
                new List<RefreshToken>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        AdminId = _adminId,
                        Token = "other-device-token",
                        ExpiresAt = DateTime.UtcNow.AddDays(1),
                    },
                }
            );
        _revocationCache
            .MarkRevokedAsync(_adminId, Arg.Any<CancellationToken>())
            .Returns(
                Task.FromException<DateTimeOffset>(
                    new InvalidOperationException("Cache unavailable")
                )
            );

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _handler.Handle(
                new RevokeAllSessionsCommand(_adminId, "current-refresh-token"),
                CancellationToken.None
            )
        );

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        _auditHubSubscriptions.Received(1).RequestAdminRevocation(_adminId);
    }

    [Fact]
    public async Task Handle_ShouldBlacklistSiblingSessionJtis_WithoutAccountWideCutoff_WhenPreservingCurrentSession()
    {
        const string currentToken = "current-refresh-token";
        var bytes = System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(currentToken)
        );
        var currentTokenHash = Convert.ToHexString(bytes).ToLowerInvariant();

        var callerSessionId = Guid.NewGuid();
        var siblingSession1Id = Guid.NewGuid();
        var siblingSession2Id = Guid.NewGuid();
        _tokenRepository
            .GetActiveByAdminIdAsync(_adminId, Arg.Any<CancellationToken>())
            .Returns(
                new List<RefreshToken>
                {
                    new()
                    {
                        Id = callerSessionId,
                        AdminId = _adminId,
                        Token = currentTokenHash,
                        ExpiresAt = DateTime.UtcNow.AddDays(1),
                    },
                    new()
                    {
                        Id = siblingSession1Id,
                        AdminId = _adminId,
                        Token = "sibling-hash-1",
                        ExpiresAt = DateTime.UtcNow.AddDays(1),
                    },
                    new()
                    {
                        Id = siblingSession2Id,
                        AdminId = _adminId,
                        Token = "sibling-hash-2",
                        ExpiresAt = DateTime.UtcNow.AddDays(1),
                    },
                }
            );
        _revocationCache
            .GetSessionJtiAsync(callerSessionId, Arg.Any<CancellationToken>())
            .Returns("jti-caller");
        _revocationCache
            .GetSessionJtiAsync(siblingSession1Id, Arg.Any<CancellationToken>())
            .Returns("jti-sibling-1");
        _revocationCache
            .GetSessionJtiAsync(siblingSession2Id, Arg.Any<CancellationToken>())
            .Returns("jti-sibling-2");

        var result = await _handler.Handle(
            new RevokeAllSessionsCommand(_adminId, currentToken),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(2);
        await _tokenRepository
            .Received(1)
            .RevokeAllExceptAsync(
                _adminId,
                currentToken,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
        await _revocationCache
            .Received(1)
            .MarkJtiRevokedAsync(
                "jti-sibling-1",
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            );
        await _revocationCache
            .Received(1)
            .MarkJtiRevokedAsync(
                "jti-sibling-2",
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            );
        await _revocationCache
            .DidNotReceive()
            .MarkJtiRevokedAsync("jti-caller", Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
        await _revocationCache.DidNotReceiveWithAnyArgs().MarkRevokedAsync(default);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        _auditHubSubscriptions.Received(1).RequestAdminRevocation(_adminId);
    }
}
