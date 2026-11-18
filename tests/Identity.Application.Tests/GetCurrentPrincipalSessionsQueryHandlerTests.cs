using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Queries.Admin;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

public sealed class GetCurrentPrincipalSessionsQueryHandlerTests
{
    private readonly IRefreshTokenRepository _tokenRepository =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly GetCurrentPrincipalSessionsQueryHandler _handler;
    private readonly Guid _adminId = Guid.NewGuid();

    public GetCurrentPrincipalSessionsQueryHandlerTests()
    {
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(call => $"enc_{call.Arg<Guid>()}");
        _handler = new GetCurrentPrincipalSessionsQueryHandler(_tokenRepository, _idEncryption);
    }

    [Fact]
    public async Task Handle_ShouldReturnMappedSessions_AndIdentifyCurrentSessionByRawToken()
    {
        var rawCurrentToken = "my-secret-current-refresh-token";
        var bytes = System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(rawCurrentToken)
        );
        var currentHash = Convert.ToHexString(bytes).ToLowerInvariant();

        var session1Id = Guid.NewGuid();
        var session2Id = Guid.NewGuid();

        var tokens = new List<RefreshToken>
        {
            new()
            {
                Id = session1Id,
                AdminId = _adminId,
                Token = currentHash,
                DeviceInfo = "Chrome on Windows",
                IpAddress = "192.168.1.10",
                CreatedAt = DateTime.UtcNow.AddHours(-1),
                ExpiresAt = DateTime.UtcNow.AddDays(7),
                ImpersonatorAdminId = null,
            },
            new()
            {
                Id = session2Id,
                AdminId = _adminId,
                Token = "some-other-hashed-token-value-64-chars-long-abcdef012345678901234567",
                DeviceInfo = "Safari on iOS",
                IpAddress = "10.0.0.1",
                CreatedAt = DateTime.UtcNow.AddHours(-24),
                ExpiresAt = DateTime.UtcNow.AddDays(6),
                ImpersonatorAdminId = null,
            },
        };

        _tokenRepository
            .GetActiveByAdminIdAsync(_adminId, Arg.Any<CancellationToken>())
            .Returns(tokens);

        var result = await _handler.Handle(
            new GetCurrentPrincipalSessionsQuery(_adminId, rawCurrentToken),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(2);

        var current = result.Value.Single(s => s.Id == $"enc_{session1Id}");
        current.IsCurrent.Should().BeTrue();
        current.DeviceInfo.Should().Be("Chrome on Windows");

        var other = result.Value.Single(s => s.Id == $"enc_{session2Id}");
        other.IsCurrent.Should().BeFalse();
        other.DeviceInfo.Should().Be("Safari on iOS");
    }

    [Fact]
    public async Task Handle_ShouldIdentifyCurrentSession_WhenPassedAlreadyHashedToken()
    {
        var hashedToken = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855";
        var sessionId = Guid.NewGuid();

        var tokens = new List<RefreshToken>
        {
            new()
            {
                Id = sessionId,
                AdminId = _adminId,
                Token = hashedToken,
                DeviceInfo = "Firefox on Linux",
                IpAddress = "127.0.0.1",
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddDays(7),
            },
        };

        _tokenRepository
            .GetActiveByAdminIdAsync(_adminId, Arg.Any<CancellationToken>())
            .Returns(tokens);

        var result = await _handler.Handle(
            new GetCurrentPrincipalSessionsQuery(_adminId, hashedToken),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value[0].IsCurrent.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldCorrectlyMapImpersonatedSession()
    {
        var impersonatorId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();

        var tokens = new List<RefreshToken>
        {
            new()
            {
                Id = sessionId,
                AdminId = _adminId,
                Token = "hash",
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddDays(1),
                ImpersonatorAdminId = impersonatorId,
            },
        };

        _tokenRepository
            .GetActiveByAdminIdAsync(_adminId, Arg.Any<CancellationToken>())
            .Returns(tokens);

        var result = await _handler.Handle(
            new GetCurrentPrincipalSessionsQuery(_adminId, null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value[0].IsImpersonated.Should().BeTrue();
        result.Value[0].ImpersonatorAdminId.Should().Be($"enc_{impersonatorId}");
    }
}
