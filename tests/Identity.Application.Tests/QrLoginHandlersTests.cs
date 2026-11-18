using AstraFlow.Mapper;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.QrLogin;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

public sealed class QrLoginHandlersTests
{
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IQrLoginSessionRepository _sessionRepository =
        Substitute.For<IQrLoginSessionRepository>();
    private readonly IAdminRepository _adminRepository = Substitute.For<IAdminRepository>();
    private readonly IRefreshTokenRepository _refreshTokenRepository =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IJwtService _jwtService = Substitute.For<IJwtService>();
    private readonly IAdminSecurityService _adminSecurityService =
        Substitute.For<IAdminSecurityService>();
    private readonly IAdminPermissionCache _permissionCache =
        Substitute.For<IAdminPermissionCache>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();
    private readonly IIdEncryptionService _idEncryptionService =
        Substitute.For<IIdEncryptionService>();

    private readonly ApproveQrSessionCommandHandler _handler;

    public QrLoginHandlersTests()
    {
        _handler = new ApproveQrSessionCommandHandler(
            _currentUser,
            _sessionRepository,
            _adminRepository,
            _refreshTokenRepository,
            _unitOfWork,
            _jwtService,
            _adminSecurityService,
            _permissionCache,
            _auditService,
            _idEncryptionService,
            Substitute.For<ILogger<ApproveQrSessionCommandHandler>>()
        );
    }

    /// <summary>
    /// Regression test for SF-2: QR-login approval must not mint a fresh, independent session
    /// for the initiating (desktop) device when the approving admin has 2FA enabled. The
    /// mobile device's own JWT does not prove a 2FA challenge was completed for THIS approval,
    /// so approval must fail closed instead of silently handing out a full session.
    /// </summary>
    [Fact]
    public async Task ApproveQrSession_ShouldBlockApproval_AndNeverIssueTokens_WhenApproverHasTwoFactorEnabled()
    {
        var approverId = Guid.NewGuid();
        _currentUser.Id.Returns(approverId);

        var session = new QrLoginSession
        {
            Id = Guid.NewGuid(),
            SessionToken = "qr-session-token",
            Status = QrSessionStatus.Pending,
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
        };
        _sessionRepository
            .GetBySessionTokenAsync("qr-session-token", Arg.Any<CancellationToken>())
            .Returns(session);

        var admin = new Admin
        {
            Id = approverId,
            Username = "mfa-admin",
            IsTwoFactorEnabled = true,
        };
        _adminRepository.GetWithRolesAsync(approverId, Arg.Any<CancellationToken>()).Returns(admin);

        var result = await _handler.Handle(
            new ApproveQrSessionCommand("qr-session-token", "Mobile Device", "127.0.0.1"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TwoFactorCodeRequired);

        // Session must stay untouched — never transitions to Approved, never gets tokens.
        session.Status.Should().Be(QrSessionStatus.Pending);
        session.AccessToken.Should().BeNull();
        session.RefreshTokenValue.Should().BeNull();

        await _refreshTokenRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await _sessionRepository
            .DidNotReceiveWithAnyArgs()
            .TryUpdateStatusAsync(default, default, default, default);
        _permissionCache
            .DidNotReceiveWithAnyArgs()
            .PrimeCache(default, default!, default!, default!, default!, default);
    }

    [Fact]
    public async Task ApproveQrSession_ShouldIssueTokens_WhenApproverHasNoTwoFactorEnabled()
    {
        var approverId = Guid.NewGuid();
        _currentUser.Id.Returns(approverId);

        var session = new QrLoginSession
        {
            Id = Guid.NewGuid(),
            SessionToken = "qr-session-token-2",
            Status = QrSessionStatus.Pending,
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
        };
        _sessionRepository
            .GetBySessionTokenAsync("qr-session-token-2", Arg.Any<CancellationToken>())
            .Returns(session);

        var admin = new Admin
        {
            Id = approverId,
            Username = "plain-admin",
            IsTwoFactorEnabled = false,
        };
        _adminRepository.GetWithRolesAsync(approverId, Arg.Any<CancellationToken>()).Returns(admin);

        var tokenData = new TokenGenerationModel(
            Roles: new List<string>(),
            Permissions: new List<string>(),
            TenantId: null,
            HierarchyPath: "",
            RestrictedFields: new Dictionary<string, List<string>>(),
            PermissionScopes: new Dictionary<string, string>(),
            IsSystemProtectedAdmin: false
        );
        _adminSecurityService.ExtractTokenData(admin).Returns(tokenData);
        _jwtService
            .GenerateAdminToken(approverId, admin.Username, null, "", false)
            .Returns("desktop-access-token");
        _jwtService.GenerateRefreshToken().Returns("desktop-refresh-token");
        _sessionRepository
            .TryUpdateStatusAsync(
                session.Id,
                QrSessionStatus.Pending,
                QrSessionStatus.Approved,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _idEncryptionService.Encrypt(session.Id).Returns("encrypted-session-id");

        var result = await _handler.Handle(
            new ApproveQrSessionCommand("qr-session-token-2", "Mobile Device", "127.0.0.1"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        session.AccessToken.Should().Be("desktop-access-token");
        session.RefreshTokenValue.Should().Be("desktop-refresh-token");
        await _refreshTokenRepository
            .Received(1)
            .AddAsync(
                Arg.Is<RefreshToken>(rt =>
                    rt.AdminId == approverId && rt.Token == "desktop-refresh-token"
                ),
                Arg.Any<CancellationToken>()
            );
    }
}
