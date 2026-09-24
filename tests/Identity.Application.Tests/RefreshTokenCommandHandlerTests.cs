using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AwesomeAssertions;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

public sealed class RefreshTokenCommandHandlerTests
{
    private readonly IRefreshTokenRepository _refreshTokenRepository = Substitute.For<IRefreshTokenRepository>();
    private readonly IAdminRepository _adminRepository = Substitute.For<IAdminRepository>();
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IJwtService _jwtService = Substitute.For<IJwtService>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IAdminSecurityService _adminSecurityService = Substitute.For<IAdminSecurityService>();
    private readonly IAdminPermissionCache _permissionCache = Substitute.For<IAdminPermissionCache>();
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider = Substitute.For<ISubscriptionStatusProvider>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private readonly RefreshTokenCommandHandler _handler;

    public RefreshTokenCommandHandlerTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _handler = new RefreshTokenCommandHandler(
            _refreshTokenRepository,
            _adminRepository,
            _userRepository,
            _jwtService,
            _unitOfWork,
            _adminSecurityService,
            _permissionCache,
            _subscriptionStatusProvider,
            _localizer);
    }

    private static RefreshToken CreateUserToken(Guid userId, string value = "valid-refresh-token") => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        Token = value,
        CreatedAt = DateTime.UtcNow.AddHours(-1),
        ExpiresAt = DateTime.UtcNow.AddHours(23),
    };

    /// <summary>
    /// Regression test for SF-5: a deactivated user must not be able to keep refreshing their
    /// session — the User branch must re-check IsActive the same way the Admin branch already
    /// does, instead of unconditionally minting a new access token from a stale DB row.
    /// </summary>
    [Fact]
    public async Task Handle_ShouldRejectRefresh_WhenUserIsDeactivated()
    {
        var userId = Guid.NewGuid();
        var token = CreateUserToken(userId);
        var user = new User
        {
            Id = userId,
            Username = "deactivated-user",
            TenantId = Guid.NewGuid(),
            IsActive = false,
        };
        _refreshTokenRepository.GetByTokenAsync(token.Token, Arg.Any<CancellationToken>()).Returns(token);
        _userRepository.GetByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(user);

        var result = await _handler.Handle(
            new RefreshTokenCommand(token.Token, "TestDevice", "127.0.0.1"),
            CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AccountDeactivated);
        await _refreshTokenRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    /// <summary>
    /// Regression test for SF-5: a soft-deleted user must not be able to keep refreshing
    /// their session either.
    /// </summary>
    [Fact]
    public async Task Handle_ShouldRejectRefresh_WhenUserIsSoftDeleted()
    {
        var userId = Guid.NewGuid();
        var token = CreateUserToken(userId);
        var user = new User
        {
            Id = userId,
            Username = "deleted-user",
            TenantId = Guid.NewGuid(),
            IsActive = true,
            IsDeleted = true,
        };
        _refreshTokenRepository.GetByTokenAsync(token.Token, Arg.Any<CancellationToken>()).Returns(token);
        _userRepository.GetByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(user);

        var result = await _handler.Handle(
            new RefreshTokenCommand(token.Token, "TestDevice", "127.0.0.1"),
            CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AccountDeactivated);
        await _refreshTokenRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task Handle_ShouldIssueNewToken_WhenUserIsActive()
    {
        var userId = Guid.NewGuid();
        var token = CreateUserToken(userId);
        var user = new User
        {
            Id = userId,
            Username = "active-user",
            TenantId = Guid.NewGuid(),
            IsActive = true,
            IsDeleted = false,
        };
        _refreshTokenRepository.GetByTokenAsync(token.Token, Arg.Any<CancellationToken>()).Returns(token);
        _userRepository.GetByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        _jwtService.GenerateUserToken(userId, user.Username, user.TenantId).Returns("new-access-token");
        _jwtService.GenerateRefreshToken().Returns("new-refresh-token");

        var result = await _handler.Handle(
            new RefreshTokenCommand(token.Token, "TestDevice", "127.0.0.1"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.AccessToken.Should().Be("new-access-token");
        result.Value.RefreshToken.Should().Be("new-refresh-token");
        await _refreshTokenRepository.Received(1).AddAsync(
            Arg.Is<RefreshToken>(rt => rt.UserId == userId && rt.Token == "new-refresh-token"),
            Arg.Any<CancellationToken>());
    }
}
