using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.QrLogin;
using Identity.Application.DTOs.Auth;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

public sealed class QrLoginHandlersTests
{
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IQrLoginSessionRepository _sessionRepository =
        Substitute.For<IQrLoginSessionRepository>();
    private readonly IUserRepository _adminRepository = Substitute.For<IUserRepository>();
    private readonly IRefreshTokenRepository _refreshTokenRepository =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IJwtService _jwtService = Substitute.For<IJwtService>();
    private readonly IAdminSecurityService _adminSecurityService =
        Substitute.For<IAdminSecurityService>();
    private readonly IAdminPermissionCache _permissionCache =
        Substitute.For<IAdminPermissionCache>();
    private readonly ITwoFactorPendingTicketService _twoFactorTickets =
        Substitute.For<ITwoFactorPendingTicketService>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();
    private readonly IIdEncryptionService _idEncryptionService =
        Substitute.For<IIdEncryptionService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private readonly CreateQrSessionCommandHandler _createHandler;
    private readonly ApproveQrSessionCommandHandler _approveHandler;
    private readonly CheckQrSessionStatusCommandHandler _statusHandler;
    private readonly RejectQrSessionCommandHandler _rejectHandler;

    public QrLoginHandlersTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        _createHandler = new CreateQrSessionCommandHandler(
            _sessionRepository,
            _unitOfWork,
            _idEncryptionService,
            _localizer,
            Substitute.For<ILogger<CreateQrSessionCommandHandler>>()
        );

        _approveHandler = new ApproveQrSessionCommandHandler(
            _currentUser,
            _sessionRepository,
            _adminRepository,
            _auditService,
            _idEncryptionService,
            _localizer,
            Substitute.For<ILogger<ApproveQrSessionCommandHandler>>()
        );

        _statusHandler = new CheckQrSessionStatusCommandHandler(
            _sessionRepository,
            _adminRepository,
            _refreshTokenRepository,
            _unitOfWork,
            _jwtService,
            _adminSecurityService,
            _permissionCache,
            _twoFactorTickets,
            _idEncryptionService,
            _mapper,
            _localizer,
            Substitute.For<ILogger<CheckQrSessionStatusCommandHandler>>()
        );

        _rejectHandler = new RejectQrSessionCommandHandler(
            _currentUser,
            _sessionRepository,
            _adminRepository,
            _auditService,
            _localizer,
            Substitute.For<ILogger<RejectQrSessionCommandHandler>>()
        );
    }

    private static TokenGenerationModel EmptyTokenData(Guid? tenantId = null) =>
        new(
            Roles: new List<string>(),
            Permissions: new List<string>(),
            TenantId: tenantId,
            HierarchyPath: "",
            RestrictedFields: new Dictionary<string, List<string>>(),
            PermissionScopes: new Dictionary<string, string>(),
            IsSystemProtectedAdmin: false
        );

    // ── CreateQrSession ──────────────────────────────────────────────────────

    [Fact]
    public async Task CreateQrSession_ShouldRejectRawGuidOrMalformedTenantId_With422ValidationError()
    {
        var rawGuid = Guid.NewGuid().ToString();
        _idEncryptionService.TryDecrypt(rawGuid).Returns((Guid?)null);

        var result = await _createHandler.Handle(
            new CreateQrSessionCommand(rawGuid, "127.0.0.1", "Chrome"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _sessionRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task CreateQrSession_ShouldDecryptEncryptedTenantId_AndAllowEmptyForPlatform()
    {
        var tenantId = Guid.NewGuid();
        _idEncryptionService.TryDecrypt("enc-tenant").Returns(tenantId);
        _idEncryptionService.Encrypt(Arg.Any<Guid>()).Returns("enc-session");

        QrLoginSession? savedTenantSession = null;
        _sessionRepository
            .AddAsync(
                Arg.Do<QrLoginSession>(s => savedTenantSession = s),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => ci.Arg<QrLoginSession>());

        var tenantRes = await _createHandler.Handle(
            new CreateQrSessionCommand("enc-tenant", "127.0.0.1", "Chrome"),
            CancellationToken.None
        );
        tenantRes.IsSuccess.Should().BeTrue();
        savedTenantSession!.TenantId.Should().Be(tenantId);

        QrLoginSession? savedPlatformSession = null;
        _sessionRepository
            .AddAsync(
                Arg.Do<QrLoginSession>(s => savedPlatformSession = s),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => ci.Arg<QrLoginSession>());

        var platformRes = await _createHandler.Handle(
            new CreateQrSessionCommand(null, "127.0.0.1", "Chrome"),
            CancellationToken.None
        );
        platformRes.IsSuccess.Should().BeTrue();
        savedPlatformSession!.TenantId.Should().BeNull();
    }

    // ── ApproveQrSession ─────────────────────────────────────────────────────

    /// <summary>
    /// 2FA-enabled approvers act from an already-authenticated 2FA session, so approval succeeds
    /// without storing secrets on the session row; the desktop receives its tokens on collection.
    /// </summary>
    [Fact]
    public async Task ApproveQrSession_ShouldAllowTwoFactorEnabledApprover_AndStoreNoSecretsOnSession()
    {
        var approverId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _currentUser.Id.Returns(approverId);

        var session = new QrLoginSession
        {
            Id = Guid.NewGuid(),
            SessionToken = "qr-tenant-token",
            Status = QrSessionStatus.Pending,
            TenantId = tenantId,
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
        };
        _sessionRepository
            .GetBySessionTokenAsync("qr-tenant-token", Arg.Any<CancellationToken>())
            .Returns(session);

        var approver = new global::Identity.Domain.Entities.User
        {
            Id = approverId,
            Username = "mfa-tenant-admin",
            TenantId = tenantId,
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
        };
        _adminRepository
            .GetWithRolesAsync(approverId, Arg.Any<CancellationToken>())
            .Returns(approver);
        _sessionRepository
            .TryApproveAsync(session.Id, approverId, Arg.Any<CancellationToken>())
            .Returns(true);
        _idEncryptionService.Encrypt(session.Id).Returns("enc-session-id");

        var result = await _approveHandler.Handle(
            new ApproveQrSessionCommand("qr-tenant-token", "Mobile", "127.0.0.1"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.SessionId.Should().Be("enc-session-id");
        // No tokens are minted or persisted at approval time.
        session.AccessToken.Should().BeNull();
        session.RefreshTokenValue.Should().BeNull();
        await _refreshTokenRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Theory]
    [InlineData(true, false)] // Tenant A admin trying to approve Tenant B session
    [InlineData(false, true)] // Platform admin trying to approve Tenant session
    [InlineData(true, true)] // Tenant admin trying to approve Platform session
    public async Task ApproveQrSession_ShouldForbidCrossTenantApproval(
        bool approverHasTenant,
        bool mismatchTarget
    )
    {
        var approverId = Guid.NewGuid();
        _currentUser.Id.Returns(approverId);

        Guid? approverTenant = approverHasTenant ? Guid.NewGuid() : null;
        Guid? sessionTenant = (approverHasTenant, mismatchTarget) switch
        {
            (true, false) => Guid.NewGuid(), // different tenant
            (false, true) => Guid.NewGuid(), // platform approver, tenant session
            (true, true) => null, // tenant approver, platform session
            _ => Guid.NewGuid(),
        };

        var session = new QrLoginSession
        {
            Id = Guid.NewGuid(),
            SessionToken = "cross-tenant-token",
            Status = QrSessionStatus.Pending,
            TenantId = sessionTenant,
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
        };
        _sessionRepository
            .GetBySessionTokenAsync("cross-tenant-token", Arg.Any<CancellationToken>())
            .Returns(session);

        var approver = new global::Identity.Domain.Entities.User
        {
            Id = approverId,
            Username = "approver",
            TenantId = approverTenant,
            IsActive = true,
            IsAccountActivated = true,
        };
        _adminRepository
            .GetWithRolesAsync(approverId, Arg.Any<CancellationToken>())
            .Returns(approver);

        var result = await _approveHandler.Handle(
            new ApproveQrSessionCommand("cross-tenant-token", "Mobile", "127.0.0.1"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _sessionRepository
            .DidNotReceiveWithAnyArgs()
            .TryApproveAsync(default, default, default);
    }

    [Fact]
    public async Task ApproveQrSession_ShouldRejectLockedApprover()
    {
        var approverId = Guid.NewGuid();
        _currentUser.Id.Returns(approverId);

        var session = new QrLoginSession
        {
            Id = Guid.NewGuid(),
            SessionToken = "locked-qr",
            Status = QrSessionStatus.Pending,
            TenantId = null,
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
        };
        _sessionRepository
            .GetBySessionTokenAsync("locked-qr", Arg.Any<CancellationToken>())
            .Returns(session);

        var approver = new global::Identity.Domain.Entities.User
        {
            Id = approverId,
            Username = "locked-approver",
            TenantId = null,
            IsActive = true,
            IsAccountActivated = true,
            LockoutEnd = DateTime.UtcNow.AddMinutes(5),
        };
        _adminRepository
            .GetWithRolesAsync(approverId, Arg.Any<CancellationToken>())
            .Returns(approver);

        var result = await _approveHandler.Handle(
            new ApproveQrSessionCommand("locked-qr", "Mobile", "127.0.0.1"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AccountLocked);
        result.Error.Message.Should().Be("auth.accountLocked");
        await _sessionRepository
            .DidNotReceiveWithAnyArgs()
            .TryApproveAsync(default, default, default);
    }

    // ── CheckQrSessionStatus (exactly-once collection & anti-replay) ─────────

    [Fact]
    public async Task CheckQrSessionStatus_ShouldDeliverTokensExactlyOnce_EvenFor2FAEnabledApprover()
    {
        var sessionId = Guid.NewGuid();
        var approverId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var session = new QrLoginSession
        {
            Id = sessionId,
            SessionToken = "approved-token",
            Status = QrSessionStatus.Approved,
            ApprovedByAdminId = approverId,
            TenantId = tenantId,
            InitiatorIp = "10.0.0.1",
            InitiatorUserAgent = "Chrome",
            ExpiresAt = DateTime.UtcNow.AddMinutes(4),
        };
        var approver = new global::Identity.Domain.Entities.User
        {
            Id = approverId,
            Username = "mfa-approver",
            FirstName = "Ada",
            LastName = "Lovelace",
            TenantId = tenantId,
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
        };

        _idEncryptionService.TryDecrypt("enc-sid").Returns(sessionId);
        _sessionRepository
            .GetByIdWithStatusAsync(sessionId, Arg.Any<CancellationToken>())
            .Returns(session);
        // First poll wins Approved -> Consumed; second poll loses (concurrent / replay).
        _sessionRepository
            .TryUpdateStatusAsync(
                sessionId,
                QrSessionStatus.Approved,
                QrSessionStatus.Consumed,
                Arg.Any<CancellationToken>()
            )
            .Returns(true, false);
        _adminRepository
            .GetWithRolesAsync(approverId, Arg.Any<CancellationToken>())
            .Returns(approver);
        _adminSecurityService.ExtractTokenData(approver).Returns(EmptyTokenData(tenantId));
        _jwtService
            .GenerateAdminToken(approverId, approver.Username, tenantId, "", false)
            .Returns("desktop-access");
        _jwtService.GenerateRefreshToken().Returns("desktop-refresh");

        var first = await _statusHandler.Handle(
            new CheckQrSessionStatusCommand("enc-sid"),
            CancellationToken.None
        );
        var second = await _statusHandler.Handle(
            new CheckQrSessionStatusCommand("enc-sid"),
            CancellationToken.None
        );

        first.IsSuccess.Should().BeTrue();
        first.Value.Status.Should().Be("approved");
        first.Value.AccessToken.Should().Be("desktop-access");
        first.Value.RefreshToken.Should().Be("desktop-refresh");
        first.Value.ApproverName.Should().Be("Ada Lovelace");

        second.IsSuccess.Should().BeTrue();
        second.Value.Status.Should().Be("consumed");
        second.Value.AccessToken.Should().BeNull();
        second.Value.RefreshToken.Should().BeNull();

        await _refreshTokenRepository
            .Received(1)
            .AddAsync(Arg.Any<RefreshToken>(), Arg.Any<CancellationToken>());
        await _adminRepository
            .Received(1)
            .UpdateLastLoginAtAsync(approverId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CheckQrSessionStatus_ShouldExpireApprovedSessionPastTtl_WithoutIssuingTokens()
    {
        var sessionId = Guid.NewGuid();
        var session = new QrLoginSession
        {
            Id = sessionId,
            SessionToken = "expired-approved",
            Status = QrSessionStatus.Approved,
            ApprovedByAdminId = Guid.NewGuid(),
            ExpiresAt = DateTime.UtcNow.AddSeconds(-5),
        };

        _idEncryptionService.TryDecrypt("enc-exp").Returns(sessionId);
        _sessionRepository
            .GetByIdWithStatusAsync(sessionId, Arg.Any<CancellationToken>())
            .Returns(session);

        var result = await _statusHandler.Handle(
            new CheckQrSessionStatusCommand("enc-exp"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be("expired");
        result.Value.AccessToken.Should().BeNull();
        result.Value.RefreshToken.Should().BeNull();
        await _sessionRepository
            .Received(1)
            .TryUpdateStatusAsync(
                sessionId,
                QrSessionStatus.Approved,
                QrSessionStatus.Expired,
                Arg.Any<CancellationToken>()
            );
        await _refreshTokenRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    // ── RejectQrSession ──────────────────────────────────────────────────────

    [Fact]
    public async Task RejectQrSession_ShouldForbidCrossTenantRejection()
    {
        var rejecterId = Guid.NewGuid();
        _currentUser.Id.Returns(rejecterId);

        var session = new QrLoginSession
        {
            Id = Guid.NewGuid(),
            SessionToken = "reject-cross",
            Status = QrSessionStatus.Pending,
            TenantId = Guid.NewGuid(),
            ExpiresAt = DateTime.UtcNow.AddMinutes(4),
        };
        _sessionRepository
            .GetBySessionTokenAsync("reject-cross", Arg.Any<CancellationToken>())
            .Returns(session);
        _adminRepository
            .GetByIdIgnoreFiltersAsync(rejecterId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = rejecterId,
                    TenantId = Guid.NewGuid(),
                    IsActive = true,
                }
            );

        var result = await _rejectHandler.Handle(
            new RejectQrSessionCommand("reject-cross"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await _sessionRepository
            .DidNotReceiveWithAnyArgs()
            .TryUpdateStatusAsync(default, default, default, default);
    }

    // ── QrLoginSessionRepository (real EF InMemory tenant-filter proof) ──────

    [Fact]
    public async Task Repository_ShouldBypassAmbientTenantFilter_AndExcludeDeletedAndExpiredRows()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var tenantA = Guid.NewGuid();
        var liveId = Guid.NewGuid();
        var deletedId = Guid.NewGuid();
        var expiredId = Guid.NewGuid();

        await using (var seedCtx = IdentityTestDbContextFactory.Create(tenantA, dbName))
        {
            seedCtx.QrLoginSessions.AddRange(
                new QrLoginSession
                {
                    Id = liveId,
                    SessionToken = "tok-live",
                    Status = QrSessionStatus.Pending,
                    TenantId = tenantA,
                    ExpiresAt = DateTime.UtcNow.AddMinutes(5),
                },
                new QrLoginSession
                {
                    Id = deletedId,
                    SessionToken = "tok-deleted",
                    Status = QrSessionStatus.Pending,
                    TenantId = tenantA,
                    IsDeleted = true,
                    ExpiresAt = DateTime.UtcNow.AddMinutes(5),
                },
                new QrLoginSession
                {
                    Id = expiredId,
                    SessionToken = "tok-expired",
                    Status = QrSessionStatus.Pending,
                    TenantId = tenantA,
                    ExpiresAt = DateTime.UtcNow.AddMinutes(-1),
                }
            );
            await seedCtx.SaveChangesAsync();
        }

        // Anonymous context (ambient TenantId == null): must still see tenantA's live row.
        await using var anonCtx = IdentityTestDbContextFactory.Create(tenantId: null, dbName);
        var repo = new QrLoginSessionRepository(anonCtx);

        (await repo.GetBySessionTokenAsync("tok-live")).Should().NotBeNull();
        (await repo.GetBySessionTokenAsync("tok-deleted")).Should().BeNull();
        (await repo.GetBySessionTokenAsync("tok-expired")).Should().BeNull();

        (await repo.GetByIdWithStatusAsync(liveId)).Should().NotBeNull();
        (await repo.GetByIdWithStatusAsync(deletedId)).Should().BeNull();
        (await repo.GetByIdWithStatusAsync(expiredId)).Should().NotBeNull();

        var deletedCount = await repo.DeleteExpiredSessionsAsync();
        deletedCount.Should().Be(1);
    }
}
