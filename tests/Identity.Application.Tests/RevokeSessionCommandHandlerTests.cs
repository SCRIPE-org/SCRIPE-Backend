using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AwesomeAssertions;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class RevokeSessionCommandHandlerTests
{
    private readonly IRefreshTokenRepository _tokenRepository = Substitute.For<IRefreshTokenRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();
    private readonly IAccountRevocationCache _revocationCache = Substitute.For<IAccountRevocationCache>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly RevokeSessionCommandHandler _handler;
    private readonly Guid _adminId = Guid.NewGuid();
    private readonly Guid _tokenId = Guid.NewGuid();

    public RevokeSessionCommandHandlerTests()
    {
        _idEncryption.TryDecrypt("encrypted-token-id").Returns(_tokenId);
        _handler = new RevokeSessionCommandHandler(
            _tokenRepository, _idEncryption, _unitOfWork, _auditService, _revocationCache, _l);
    }

    /// <summary>
    /// Regression test for SF-6: revoking a session must also mark the account so the access
    /// token that session's device already holds is rejected on its next request, not just
    /// prevented from refreshing later.
    /// </summary>
    [Fact]
    public async Task Handle_ShouldMarkTheAccountRevoked_WhenSessionIsSuccessfullyRevoked()
    {
        var token = new RefreshToken { Id = _tokenId, AdminId = _adminId, Token = "t", ExpiresAt = DateTime.UtcNow.AddDays(1) };
        _tokenRepository.GetByIdAsync(_tokenId, Arg.Any<CancellationToken>()).Returns(token);

        var result = await _handler.Handle(
            new RevokeSessionCommand(_adminId, "encrypted-token-id"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        token.RevokedAt.Should().NotBeNull();
        _revocationCache.Received(1).MarkRevoked(_adminId);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_AndNeverMarkRevoked_WhenTokenBelongsToAnotherAdmin()
    {
        var token = new RefreshToken { Id = _tokenId, AdminId = Guid.NewGuid(), Token = "t", ExpiresAt = DateTime.UtcNow.AddDays(1) };
        _tokenRepository.GetByIdAsync(_tokenId, Arg.Any<CancellationToken>()).Returns(token);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(
            new RevokeSessionCommand(_adminId, "encrypted-token-id"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        _revocationCache.DidNotReceiveWithAnyArgs().MarkRevoked(default);
    }
}
