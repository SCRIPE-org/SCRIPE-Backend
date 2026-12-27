using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.User;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class StopImpersonationCommandHandlerTests
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IRefreshTokenRepository _refreshTokenRepository =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IJwtService _jwtService = Substitute.For<IJwtService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IUserSecurityService _userSecurityService =
        Substitute.For<IUserSecurityService>();
    private readonly IUserPermissionCache _permissionCache =
        Substitute.For<IUserPermissionCache>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private StopImpersonationCommandHandler CreateHandler() =>
        new(
            _userRepository,
            _refreshTokenRepository,
            _jwtService,
            _currentUser,
            _userSecurityService,
            _permissionCache,
            _unitOfWork,
            _auditService,
            _localizer
        );

    [Fact]
    public async Task Handle_ShouldRejectAnotherUsersImpersonationToken()
    {
        var authenticatedUserId = Guid.NewGuid();
        var tokenUserId = Guid.NewGuid();
        var token = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = tokenUserId,
            ImpersonatorUserId = Guid.NewGuid(),
            Token = "dummy-refresh-token",
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(1),
        };

        _currentUser.Id.Returns(authenticatedUserId);
        _currentUser.IsOperationalUser.Returns(true);
        _refreshTokenRepository
            .GetByTokenAsync(token.Token, Arg.Any<CancellationToken>())
            .Returns(token);

        var result = await CreateHandler()
            .Handle(new StopImpersonationCommand(token.Token), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.SessionInvalidToken);
        await _userRepository.DidNotReceiveWithAnyArgs().GetWithRolesAsync(default, default);
        await _refreshTokenRepository
            .DidNotReceiveWithAnyArgs()
            .TryRevokeAsync(default, default!, default, default);
        await _refreshTokenRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await _auditService.DidNotReceiveWithAnyArgs().WriteLogAsync(default!, default);
    }
}
