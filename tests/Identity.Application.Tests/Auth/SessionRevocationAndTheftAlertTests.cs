using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Application.DTOs.User;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Regression tests verifying <c>SESS-04</c>: refresh-token reuse triggers theft audit logging
/// and real-time SignalR revocation, while single-session revocation isolates only that session's
/// tracked JWT <c>jti</c> and leaves sibling healthy devices and the caller's live stream intact.
/// </summary>
public sealed class SessionRevocationAndTheftAlertTests
{
    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        l[Arg.Any<string>(), Arg.Any<object[]>()].Returns(ci => ci.Arg<string>());
        return l;
    }

    private static AccountRevocationCache CreateRealRevocationCache() =>
        new(
            new MemoryCacheService(
                new MemoryCache(new MemoryCacheOptions()),
                NullLogger<MemoryCacheService>.Instance
            )
        );

    private static JwtService CreateRealJwtService() =>
        new(
            Microsoft.Extensions.Options.Options.Create(
                new JwtOptions
                {
                    Secret = "scripe-session-test-signing-key-32-bytes!",
                    Issuer = "SCRIPE",
                    Audience = "SCRIPE",
                    ExpiryMinutes = 30,
                    RefreshExpiryDays = 7,
                }
            )
        );

    [Fact]
    public async Task RefreshTokenReuse_ShouldEmitTheftAuditAlert_AndDisconnectAdminSignalR()
    {
        var adminId = Guid.NewGuid();
        var reusedToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = adminId,
            Token = "stolen-replayed-rt",
            CreatedAt = DateTime.UtcNow.AddHours(-1),
            ExpiresAt = DateTime.UtcNow.AddHours(23),
            RevokedAt = DateTime.UtcNow.AddMinutes(-5),
            ReplacedByToken = "newer-rt-in-chain",
            IpAddress = "203.0.113.42",
            DeviceInfo = "Compromised Browser",
        };

        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        refreshRepo
            .GetByTokenAsync("stolen-replayed-rt", Arg.Any<CancellationToken>())
            .Returns(reusedToken);
        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.ArgAt<Func<CancellationToken, Task>>(0)(ci.ArgAt<CancellationToken>(1))
            );
        var permCache = Substitute.For<IAdminPermissionCache>();
        var revCache = Substitute.For<IAccountRevocationCache>();
        var audit = Substitute.For<IAuditService>();
        var hubSubs = Substitute.For<IAuditHubSubscriptionRegistry>();

        var handler = new RefreshTokenCommandHandler(
            refreshRepo,
            Substitute.For<IUserRepository>(),
            Substitute.For<ICustomerAccountRepository>(),
            CreateRealJwtService(),
            uow,
            Substitute.For<IAdminSecurityService>(),
            permCache,
            revCache,
            Substitute.For<ISubscriptionStatusProvider>(),
            CreateLocalizer(),
            Substitute.For<IMapper>(),
            auditService: audit,
            auditHubSubscriptions: hubSubs
        );

        var result = await handler.Handle(
            new RefreshTokenCommand(
                "stolen-replayed-rt",
                "Attacker",
                "203.0.113.42",
                ExpectedPrincipalType: "user"
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.SessionRevoked);
        await refreshRepo
            .Received(1)
            .RevokeAllForAdminAsync(adminId, Arg.Any<string>(), Arg.Any<CancellationToken>());
        await revCache.Received(1).MarkRevokedAsync(adminId, Arg.Any<CancellationToken>());
        permCache.Received(1).InvalidateAdmin(adminId);
        hubSubs.Received(1).RequestAdminRevocation(adminId);
        await audit
            .Received(1)
            .LogSecurityEventAsync(
                AuditEventTypes.RefreshTokenReuseDetected,
                Arg.Is<string>(s => s.Contains(adminId.ToString(), StringComparison.Ordinal)),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task SingleSessionRevoke_ShouldBindIssuedJti_AndBlacklistOnlyTargetDevice_LeavingSiblingsAlive()
    {
        var adminId = Guid.NewGuid();
        var jwt = CreateRealJwtService();
        var revCache = CreateRealRevocationCache();
        var issuedAt = DateTime.UtcNow.AddMinutes(-2);

        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "multi.device",
            IsActive = true,
            IsAccountActivated = true,
        };
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        var adminSec = Substitute.For<IAdminSecurityService>();
        adminSec
            .ExtractTokenData(admin)
            .Returns(
                new TokenGenerationModel(
                    [],
                    [],
                    null,
                    "",
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    false
                )
            );
        var passkeyRepo = Substitute.For<IAdminPasskeyRepository>();
        passkeyRepo.GetByAdminIdAsync(adminId, Arg.Any<CancellationToken>()).Returns([]);
        var policySvc = Substitute.For<ISecurityPolicyService>();
        policySvc
            .GetEffectivePolicyAsync(null, Arg.Any<CancellationToken>())
            .Returns(
                new EffectiveSecurityPolicyDto(
                    null,
                    new PasswordPolicyDto(8, 128, false, false, false, false, null, 0, false),
                    new LockoutPolicyDto(5, 15),
                    new MfaPolicyDto(false),
                    new SessionPolicyDto(30, 7, 60, null),
                    new VerificationPolicyDto(10, 10, 3, 15, 5, 60)
                )
            );
        var mapper = Substitute.For<IMapper>();
        mapper
            .Map<UserResponse>(Arg.Any<global::Identity.Domain.Entities.User>())
            .Returns((UserResponse?)null!);

        var issuer = new SessionIssuerService(
            adminRepo,
            Substitute.For<ICustomerAccountRepository>(),
            Substitute.For<IRefreshTokenRepository>(),
            passkeyRepo,
            jwt,
            adminSec,
            Substitute.For<IAdminPermissionCache>(),
            policySvc,
            Substitute.For<ITwoFactorPendingTicketService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            mapper,
            CreateLocalizer(),
            NullLogger<SessionIssuerService>.Instance,
            accountRevocationCache: revCache
        );

        var sessionA = await issuer.IssueAdminSessionAsync(
            new UserSessionIssueRequest(admin, admin, IssuedAtUtc: issuedAt)
        );
        var sessionB = await issuer.IssueAdminSessionAsync(
            new UserSessionIssueRequest(admin, admin, IssuedAtUtc: issuedAt)
        );
        sessionA.IsSuccess.Should().BeTrue();
        sessionB.IsSuccess.Should().BeTrue();

        var jtiA = SessionJtiBindingHelper.TryExtractJti(sessionA.Value.Tokens.AccessToken)!;
        var jtiB = SessionJtiBindingHelper.TryExtractJti(sessionB.Value.Tokens.AccessToken)!;
        jtiA.Should().NotBeNullOrWhiteSpace();
        jtiB.Should().NotBeNullOrWhiteSpace();
        jtiA.Should().NotBe(jtiB);

        var rtB = sessionB.Value.IssuedRefreshToken!;
        var tokenRepo = Substitute.For<IRefreshTokenRepository>();
        tokenRepo.GetByIdAsync(rtB.Id, Arg.Any<CancellationToken>()).Returns(rtB);
        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc-rt-b").Returns(rtB.Id);
        var hubSubs = Substitute.For<IAuditHubSubscriptionRegistry>();

        var revokeHandler = new RevokeSessionCommandHandler(
            tokenRepo,
            idEnc,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            revCache,
            hubSubs,
            CreateLocalizer(),
            jwt
        );

        var revokeRes = await revokeHandler.Handle(
            new RevokeSessionCommand(adminId, "enc-rt-b"),
            CancellationToken.None
        );
        revokeRes.IsSuccess.Should().BeTrue();

        (await revCache.IsJtiRevokedAsync(jtiB)).Should().BeTrue();
        (await revCache.IsJtiRevokedAsync(jtiA)).Should().BeFalse();
        (await revCache.IsTokenRevokedAsync(adminId, issuedAt)).Should().BeFalse();
        hubSubs.DidNotReceiveWithAnyArgs().RequestAdminRevocation(default);
    }
}
