using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Admin;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class StopImpersonationCommandHandlerTests
{
    private readonly IAdminRepository _adminRepository = Substitute.For<IAdminRepository>();
    private readonly IRefreshTokenRepository _refreshTokenRepository =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IJwtService _jwtService = Substitute.For<IJwtService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IAdminSecurityService _adminSecurityService =
        Substitute.For<IAdminSecurityService>();
    private readonly IAdminPermissionCache _permissionCache =
        Substitute.For<IAdminPermissionCache>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private StopImpersonationCommandHandler CreateHandler() =>
        new(
            _adminRepository,
            _refreshTokenRepository,
            _jwtService,
            _currentUser,
            _adminSecurityService,
            _permissionCache,
            _unitOfWork,
            _auditService,
            _localizer
        );

    [Fact]
    public async Task Handle_ShouldRejectAnotherAdminsImpersonationToken()
    {
        var authenticatedAdminId = Guid.NewGuid();
        var tokenAdminId = Guid.NewGuid();
        var token = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = tokenAdminId,
            ImpersonatorAdminId = Guid.NewGuid(),
            Token = "dummy-refresh-token",
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(1),
        };

        _currentUser.Id.Returns(authenticatedAdminId);
        _currentUser.IsAdmin.Returns(true);
        _refreshTokenRepository
            .GetByTokenAsync(token.Token, Arg.Any<CancellationToken>())
            .Returns(token);

        var result = await CreateHandler()
            .Handle(new StopImpersonationCommand(token.Token), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.SessionInvalidToken);
        await _adminRepository.DidNotReceiveWithAnyArgs().GetWithRolesAsync(default, default);
        await _refreshTokenRepository
            .DidNotReceiveWithAnyArgs()
            .TryRevokeAsync(default, default!, default, default);
        await _refreshTokenRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await _auditService.DidNotReceiveWithAnyArgs().WriteLogAsync(default!, default);
    }
}
