using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Admin;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using NSubstitute;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Negative security tests for <see cref="RefreshTokenCommandHandler"/> enforcing:
/// 1. Strict zero-grace invariant (<c>REC-011</c>): re-presenting a rotated token from identical IP
///    and User-Agent MUST return <c>401 SESSION_REVOKED</c> and trigger full account revocation,
///    permission cache eviction, Sudo lock, and security audit logging (never returning fresh tokens).
/// 2. Concurrent CAS failure reconciliation distinguishing expiry (<c>SESSION_EXPIRED</c>) from
///    replay (<c>SESSION_REVOKED</c>).
/// 3. Native <c>SCRIPE-Coach-App</c> <c>Origin == null</c> preservation and terminal <c>401</c>
///    <see cref="ErrorCodes"/> clarity (<c>F-BE-ARCH-08</c>).
/// </summary>
public sealed class RefreshTokenZeroGraceAndReplayTests
{
    private readonly IRefreshTokenRepository _refreshRepo =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IAdminRepository _adminRepo = Substitute.For<IAdminRepository>();
    private readonly IUserRepository _userRepo = Substitute.For<IUserRepository>();
    private readonly IJwtService _jwtService = Substitute.For<IJwtService>();
    private readonly IIdentityUnitOfWork _uow = Substitute.For<IIdentityUnitOfWork>();
    private readonly IAdminSecurityService _adminSec = Substitute.For<IAdminSecurityService>();
    private readonly IAdminPermissionCache _permCache = Substitute.For<IAdminPermissionCache>();
    private readonly IAccountRevocationCache _revCache = Substitute.For<IAccountRevocationCache>();
    private readonly ISubscriptionStatusProvider _subProvider =
        Substitute.For<ISubscriptionStatusProvider>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ISessionIssuerService _sessionIssuer = Substitute.For<ISessionIssuerService>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();
    private readonly IAuditHubSubscriptionRegistry _auditHub =
        Substitute.For<IAuditHubSubscriptionRegistry>();
    private readonly ISudoService _sudoService = Substitute.For<ISudoService>();

    public RefreshTokenZeroGraceAndReplayTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => ci.Arg<Func<CancellationToken, Task>>()(ci.Arg<CancellationToken>()));
    }

    private RefreshTokenCommandHandler CreateSut(
        IAuthOriginPolicyEvaluator? originEvaluator = null
    ) =>
        new(
            _refreshRepo,
            _adminRepo,
            _userRepo,
            _jwtService,
            _uow,
            _adminSec,
            _permCache,
            _revCache,
            _subProvider,
            _localizer,
            _mapper,
            sessionIssuerService: _sessionIssuer,
            auditService: _auditService,
            auditHubSubscriptions: _auditHub,
            sudoService: _sudoService,
            authOriginPolicyEvaluator: originEvaluator
        );

    [Fact]
    public async Task AdminSessionIssuer_RePresentingRotatedTokenImmediatelyFromSameIpAndUa_RevokesWholeFamilyWithoutGrace()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        const string clientIp = "198.51.100.42";
        const string userAgent = "Mozilla/5.0 (Windows NT 10.0) AppleWebKit/537.36";

        var admin = new Admin
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "coach.lead",
            Email = "lead@club.test",
            IsActive = true,
            IsAccountActivated = true,
            Tenant = new Tenant
            {
                Id = tenantId,
                Name = "Club",
                Code = "CLUB",
                IsActive = true,
            },
        };
        var tokenT1 = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TenantId = tenantId,
            Token = "tok-t1",
            CreatedAt = DateTime.UtcNow.AddMinutes(-5),
            ExpiresAt = DateTime.UtcNow.AddHours(12),
            IpAddress = clientIp,
            DeviceInfo = userAgent,
        };
        var rotatedT1 = new RefreshToken
        {
            Id = tokenT1.Id,
            AdminId = adminId,
            TenantId = tenantId,
            Token = "tok-t1",
            CreatedAt = tokenT1.CreatedAt,
            ExpiresAt = tokenT1.ExpiresAt,
            RevokedAt = DateTime.UtcNow,
            ReplacedByToken = "tok-t2",
            IpAddress = clientIp,
            DeviceInfo = userAgent,
        };

        var reads = 0;
        _refreshRepo
            .GetByTokenAsync("tok-t1", Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult<RefreshToken?>(reads++ == 0 ? tokenT1 : rotatedT1));
        _adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        // Concurrent CAS failure from ISessionIssuerService
        _sessionIssuer
            .IssueAdminSessionAsync(
                Arg.Any<AdminSessionIssueRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Failure<SessionIssueResult>(
                    Error.Unauthorized(ErrorCodes.SessionRevoked, "session.revoked")
                )
            );

        var sut = CreateSut();

        // 1ms later, IDENTICAL IP + User-Agent re-presenting T1 that lost CAS race to T2
        var raceReplay = await sut.Handle(
            new RefreshTokenCommand("tok-t1", userAgent, clientIp, ExpectedPrincipalType: "admin"),
            CancellationToken.None
        );

        raceReplay.IsFailure.Should().BeTrue();
        raceReplay.Error.Code.Should().Be(ErrorCodes.SessionRevoked);

        // Subsequent direct presentation of rotated T1 with IDENTICAL IP + User-Agent MUST ALSO fail closed
        var directReplay = await sut.Handle(
            new RefreshTokenCommand("tok-t1", userAgent, clientIp, ExpectedPrincipalType: "admin"),
            CancellationToken.None
        );
        directReplay.IsFailure.Should().BeTrue();
        directReplay.Error.Code.Should().Be(ErrorCodes.SessionRevoked);

        await _refreshRepo
            .Received(2)
            .RevokeAllForAdminAsync(
                adminId,
                "Refresh token reuse detected",
                Arg.Any<CancellationToken>()
            );
        await _revCache.Received(2).MarkRevokedAsync(adminId, Arg.Any<CancellationToken>());
        _permCache.Received(2).InvalidateAdmin(adminId);
        _auditHub.Received(2).RequestAdminRevocation(adminId);
        await _sudoService.Received(2).LockAsync(adminId, Arg.Any<CancellationToken>());
        await _auditService
            .Received(2)
            .LogSecurityEventAsync(
                AuditEventTypes.RefreshTokenReuseDetected,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task AdminSessionIssuer_ConcurrentExpiryBeforeCas_ReturnsSessionExpiredWithoutWipingSessions()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var token = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TenantId = tenantId,
            Token = "expiring-t1",
            CreatedAt = DateTime.UtcNow.AddHours(-24),
            ExpiresAt = DateTime.UtcNow.AddMinutes(1),
        };
        var expiredAuthoritative = new RefreshToken
        {
            Id = token.Id,
            AdminId = adminId,
            TenantId = tenantId,
            Token = "expiring-t1",
            CreatedAt = token.CreatedAt,
            ExpiresAt = DateTime.UtcNow.AddSeconds(-1),
            RevokedAt = null,
            ReplacedByToken = null,
        };

        var reads = 0;
        _refreshRepo
            .GetByTokenAsync("expiring-t1", Arg.Any<CancellationToken>())
            .Returns(_ =>
                Task.FromResult<RefreshToken?>(reads++ == 0 ? token : expiredAuthoritative)
            );
        _adminRepo
            .GetWithRolesAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(
                new Admin
                {
                    Id = adminId,
                    TenantId = tenantId,
                    Username = "a",
                    Email = "a@b.c",
                    IsActive = true,
                    IsAccountActivated = true,
                }
            );
        _sessionIssuer
            .IssueAdminSessionAsync(
                Arg.Any<AdminSessionIssueRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Failure<SessionIssueResult>(
                    Error.Unauthorized(ErrorCodes.SessionRevoked, "session.revoked")
                )
            );

        var sut = CreateSut();
        var result = await sut.Handle(
            new RefreshTokenCommand(
                "expiring-t1",
                "UA",
                "10.0.0.1",
                ExpectedPrincipalType: "admin"
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.SessionExpired);
        await _refreshRepo
            .DidNotReceiveWithAnyArgs()
            .RevokeAllForAdminAsync(default, default, default);
        await _revCache.DidNotReceiveWithAnyArgs().MarkRevokedAsync(default, default);
    }

    [Fact]
    public async Task UserRefresh_NativeMobileNullOrigin_SucceedsAndEmitsTerminalErrorCodes()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var domainRepo = Substitute.For<ITenantDomainRepository>();
        var realOriginEvaluator = new AuthOriginPolicyEvaluator(
            domainRepo,
            Microsoft.Extensions.Options.Options.Create(new TenancySettings())
        );

        var user = new User
        {
            Id = userId,
            TenantId = tenantId,
            Username = "coach.mobile",
            Email = "coach@club.test",
            IsActive = true,
            IsAccountActivated = true,
            Tenant = new Tenant
            {
                Id = tenantId,
                Name = "Club",
                Code = "CLUB",
                IsActive = true,
            },
        };
        var userToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TenantId = tenantId,
            Token = "mobile-rt-1",
            CreatedAt = DateTime.UtcNow.AddMinutes(-10),
            ExpiresAt = DateTime.UtcNow.AddDays(6),
        };

        _refreshRepo
            .GetByTokenAsync("mobile-rt-1", Arg.Any<CancellationToken>())
            .Returns(userToken);
        _userRepo.GetByIdIgnoreFiltersAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        _sessionIssuer
            .IssueUserSessionAsync(Arg.Any<UserSessionIssueRequest>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new SessionIssueResult(
                        Tokens: new TokenResponse(
                            "jwt-mobile",
                            "mobile-rt-2",
                            DateTime.UtcNow.AddMinutes(30)
                        ),
                        IssuedRefreshToken: new RefreshToken { Token = "mobile-rt-2" },
                        AdminTokenData: null,
                        UsedPendingTicketChallenge: false
                    )
                )
            );

        var sut = CreateSut(realOriginEvaluator);

        var ok = await sut.Handle(
            new RefreshTokenCommand(
                "mobile-rt-1",
                "Dart/3.6 (dart:io)",
                "203.0.113.50",
                RequestOrigin: null,
                ExpectedPrincipalType: "user"
            ),
            CancellationToken.None
        );

        ok.IsSuccess.Should().BeTrue();
        ok.Value.AccessToken.Should().Be("jwt-mobile");
        ok.Value.RefreshToken.Should().Be("mobile-rt-2");

        // Missing token yields terminal SessionInvalidToken (not transient/429)
        _refreshRepo
            .GetByTokenAsync("unknown-rt", Arg.Any<CancellationToken>())
            .Returns((RefreshToken?)null);
        var invalid = await sut.Handle(
            new RefreshTokenCommand(
                "unknown-rt",
                "Dart/3.6",
                "203.0.113.50",
                RequestOrigin: null,
                ExpectedPrincipalType: "user"
            ),
            CancellationToken.None
        );
        invalid.IsFailure.Should().BeTrue();
        invalid.Error.Type.Should().Be(ErrorType.Unauthorized);
        invalid.Error.Code.Should().Be(ErrorCodes.SessionInvalidToken);
    }
}
