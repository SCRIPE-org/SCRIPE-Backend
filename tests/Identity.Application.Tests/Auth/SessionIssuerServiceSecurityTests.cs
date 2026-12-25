using System.Text.Json;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Application.DTOs.User;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Security unit tests verifying <see cref="ISessionIssuerService"/> session lifetime bounds,
/// non-extending <see cref="RefreshToken.AbsoluteExpiresAt"/> rotation ceilings, concurrency pruning,
/// strict <c>MustChangePassword -&gt; RequireMfaEnrollment</c> ordering, and <see cref="ForceChangePasswordCommandHandler"/> integration.
/// </summary>
public sealed class SessionIssuerServiceSecurityTests
{
    private readonly IUserRepository _adminRepo = Substitute.For<IUserRepository>();
    private readonly ICustomerAccountRepository _userRepo =
        Substitute.For<ICustomerAccountRepository>();
    private readonly IRefreshTokenRepository _refreshRepo =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IAdminPasskeyRepository _passkeyRepo =
        Substitute.For<IAdminPasskeyRepository>();
    private readonly IJwtService _jwtService = Substitute.For<IJwtService>();
    private readonly IAdminSecurityService _adminSec = Substitute.For<IAdminSecurityService>();
    private readonly IAdminPermissionCache _permCache = Substitute.For<IAdminPermissionCache>();
    private readonly ISecurityPolicyService _policySvc = Substitute.For<ISecurityPolicyService>();
    private readonly ITwoFactorPendingTicketService _tickets =
        Substitute.For<ITwoFactorPendingTicketService>();
    private readonly IIdentityUnitOfWork _uow = Substitute.For<IIdentityUnitOfWork>();
    private readonly IAuditService _audit = Substitute.For<IAuditService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IAccountRevocationCache _revCache = Substitute.For<IAccountRevocationCache>();

    private SessionIssuerService CreateIssuer()
    {
        _l[Arg.Any<string>(), Arg.Any<object[]>()].Returns(c => (string)c[0]);
        _l[Arg.Any<string>()].Returns(c => (string)c[0]);
        _jwtService.GenerateRefreshToken().Returns("rt-new-token");
        _jwtService
            .GenerateAdminToken(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<string?>(),
                Arg.Any<bool>(),
                Arg.Any<Guid?>(),
                Arg.Any<bool>(),
                Arg.Any<DateTimeOffset?>(),
                Arg.Any<int?>()
            )
            .Returns("jwt-admin-token");
        _adminSec
            .ExtractTokenData(Arg.Any<global::Identity.Domain.Entities.User>())
            .Returns(c =>
            {
                var a = c.Arg<global::Identity.Domain.Entities.User>();
                return new TokenGenerationModel(
                    [],
                    [],
                    a.TenantId,
                    "",
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    false
                );
            });
        _passkeyRepo.GetByAdminIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([]);
        _uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(c =>
                c.ArgAt<Func<CancellationToken, Task<Result>>>(0)(c.ArgAt<CancellationToken>(1))
            );
        _uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(c =>
                c.ArgAt<Func<CancellationToken, Task<bool>>>(0)(c.ArgAt<CancellationToken>(1))
            );
        _uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(c => c.ArgAt<Func<CancellationToken, Task>>(0)(c.ArgAt<CancellationToken>(1)));

        return new SessionIssuerService(
            _adminRepo,
            _userRepo,
            _refreshRepo,
            _passkeyRepo,
            _jwtService,
            _adminSec,
            _permCache,
            _policySvc,
            _tickets,
            _uow,
            _audit,
            _mapper,
            _l,
            NullLogger<SessionIssuerService>.Instance,
            accountRevocationCache: _revCache
        );
    }

    private static EffectiveSecurityPolicyDto Policy(
        int accessMins = 30,
        int refreshDays = 14,
        int timeoutMins = 90,
        int? maxConc = null,
        bool require2Fa = false
    ) =>
        new(
            null,
            new PasswordPolicyDto(8, 128, true, true, true, false, null, 0, false),
            new LockoutPolicyDto(5, 15),
            new MfaPolicyDto(require2Fa),
            new SessionPolicyDto(accessMins, refreshDays, timeoutMins, maxConc),
            new VerificationPolicyDto(15, 15, 3, 15, 5, 60)
        );

    [Fact]
    public async Task IssueAdminSession_ShouldApplySessionTimeout_AndPruneOldestWhenOverMaxConcurrent()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "ops",
            Email = "ops@t.test",
            TenantId = tenantId,
            IsActive = true,
            IsAccountActivated = true,
        };
        var issuer = CreateIssuer();
        _policySvc
            .GetEffectivePolicyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(Policy(accessMins: 25, timeoutMins: 45, maxConc: 2));

        var older = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = adminId,
            Token = "old-1",
            CreatedAt = DateTime.UtcNow.AddHours(-3),
            ExpiresAt = DateTime.UtcNow.AddHours(3),
        };
        var newer = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = adminId,
            Token = "old-2",
            CreatedAt = DateTime.UtcNow.AddHours(-1),
            ExpiresAt = DateTime.UtcNow.AddHours(5),
        };
        _refreshRepo
            .GetActiveTrackedByAdminIdAsync(adminId, Arg.Any<CancellationToken>())
            .Returns([older, newer]);
        _revCache
            .GetSessionJtiAsync(older.Id, Arg.Any<CancellationToken>())
            .Returns("jti-evicted-oldest");

        RefreshToken? persisted = null;
        _refreshRepo
            .When(r => r.AddAsync(Arg.Any<RefreshToken>(), Arg.Any<CancellationToken>()))
            .Do(c => persisted = c.Arg<RefreshToken>());

        var result = await issuer.IssueAdminSessionAsync(
            new UserSessionIssueRequest(admin, admin, StaySignedIn: false)
        );

        result.IsSuccess.Should().BeTrue();
        persisted.Should().NotBeNull();
        (persisted!.ExpiresAt - persisted.CreatedAt)
            .Should()
            .BeCloseTo(TimeSpan.FromMinutes(45), TimeSpan.FromSeconds(5));
        (persisted.AbsoluteExpiresAt!.Value - persisted.CreatedAt)
            .Should()
            .BeCloseTo(TimeSpan.FromHours(24), TimeSpan.FromSeconds(5));
        older.RevokedAt.HasValue.Should().BeTrue();
        newer.RevokedAt.HasValue.Should().BeFalse();
        await _revCache
            .Received(1)
            .MarkJtiRevokedAsync(
                "jti-evicted-oldest",
                TimeSpan.FromMinutes(25),
                Arg.Any<CancellationToken>()
            );
        _jwtService
            .Received(1)
            .GenerateAdminToken(
                adminId,
                "ops",
                tenantId,
                "",
                false,
                null,
                false,
                Arg.Any<DateTimeOffset?>(),
                25
            );
    }

    [Fact]
    public async Task IssueAdminSession_Rotation_ShouldPreserveAbsoluteCeiling_AndRejectWhenAbsoluteCeilingElapsed()
    {
        var adminId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "rot",
            Email = "rot@t.test",
            IsActive = true,
            IsAccountActivated = true,
        };
        var issuer = CreateIssuer();
        _policySvc
            .GetEffectivePolicyAsync(null, Arg.Any<CancellationToken>())
            .Returns(Policy(timeoutMins: 120, maxConc: 1));

        var expiredCeilingToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = adminId,
            Token = "rt-expired",
            ExpiresAt = DateTime.UtcNow.AddMinutes(30),
            AbsoluteExpiresAt = DateTime.UtcNow.AddMinutes(-1),
        };
        var rejected = await issuer.IssueAdminSessionAsync(
            new UserSessionIssueRequest(admin, admin, ReplaceRefreshToken: expiredCeilingToken)
        );
        rejected.IsFailure.Should().BeTrue();
        rejected.Error.Code.Should().Be(ErrorCodes.SessionExpired);

        var fixedCeiling = DateTime.UtcNow.AddMinutes(20);
        var activeCeilingToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = adminId,
            Token = "rt-active",
            ExpiresAt = DateTime.UtcNow.AddMinutes(30),
            AbsoluteExpiresAt = fixedCeiling,
        };
        _refreshRepo
            .TryRevokeAsync(
                activeCeilingToken.Id,
                Arg.Any<string>(),
                "rt-new-token",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        RefreshToken? rotated = null;
        _refreshRepo
            .When(r => r.AddAsync(Arg.Any<RefreshToken>(), Arg.Any<CancellationToken>()))
            .Do(c => rotated = c.Arg<RefreshToken>());

        var ok = await issuer.IssueAdminSessionAsync(
            new UserSessionIssueRequest(admin, admin, ReplaceRefreshToken: activeCeilingToken)
        );
        ok.IsSuccess.Should().BeTrue();
        rotated!.AbsoluteExpiresAt.Should().Be(fixedCeiling);
        rotated.ExpiresAt.Should().Be(fixedCeiling);
        await _refreshRepo
            .DidNotReceive()
            .GetActiveTrackedByAdminIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task IssueAdminSession_ShouldOrderMustChangePasswordBeforeMfaEnrollment_UnlessPasskeyExists()
    {
        var tenantId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "stage",
            TenantId = tenantId,
            IsActive = true,
            IsAccountActivated = true,
            MustChangePassword = true,
        };
        var issuer = CreateIssuer();
        _policySvc
            .GetEffectivePolicyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(Policy(require2Fa: true));

        var mcpPhase = await issuer.IssueAdminSessionAsync(
            new UserSessionIssueRequest(admin, admin)
        );
        mcpPhase.IsSuccess.Should().BeTrue();
        mcpPhase.Value.Tokens.MustChangePassword.Should().BeTrue();
        mcpPhase.Value.Tokens.RequireMfaEnrollment.Should().BeFalse();

        admin.MustChangePassword = false;
        var enrollPhase = await issuer.IssueAdminSessionAsync(
            new UserSessionIssueRequest(admin, admin)
        );
        enrollPhase.IsSuccess.Should().BeTrue();
        enrollPhase.Value.Tokens.RequireMfaEnrollment.Should().BeTrue();

        _passkeyRepo
            .GetByAdminIdAsync(admin.Id, Arg.Any<CancellationToken>())
            .Returns([
                new UserPasskey
                {
                    Id = Guid.NewGuid(),
                    UserId = admin.Id,
                    CredentialId = "c",
                    PublicKey = "p",
                },
            ]);
        var withPasskey = await issuer.IssueAdminSessionAsync(
            new UserSessionIssueRequest(admin, admin)
        );
        withPasskey.Value.Tokens.RequireMfaEnrollment.Should().BeFalse();
    }

    [Fact]
    public async Task ForceChangePassword_WithAuthoritativeServices_ShouldDelegateCommitFalse_AndHandOffRevokedAtToSessionIssuer()
    {
        var adminId = Guid.NewGuid();
        var roleTenantId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "forceadmin",
            Email = "fa@t.test",
            PasswordHash = "old-hash",
            MustChangePassword = true,
            IsActive = true,
            IsAccountActivated = true,
            TenantId = null,
            UserRoles =
            [
                new UserRole
                {
                    UserId = adminId,
                    TenantId = roleTenantId,
                    RoleId = Guid.NewGuid(),
                },
            ],
        };
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.IsAdmin.Returns(true);
        currentUser.IsImpersonating.Returns(false);

        _l[Arg.Any<string>()].Returns(c => (string)c[0]);
        _adminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _adminRepo
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(admin);
        _adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(c =>
                c.ArgAt<Func<CancellationToken, Task<Result>>>(0)(c.ArgAt<CancellationToken>(1))
            );
        _uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(c =>
                c.ArgAt<Func<CancellationToken, Task<bool>>>(0)(c.ArgAt<CancellationToken>(1))
            );
        _uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(c => c.ArgAt<Func<CancellationToken, Task>>(0)(c.ArgAt<CancellationToken>(1)));

        var mutationSvc = Substitute.For<IPasswordMutationService>();
        mutationSvc
            .ValidatePasswordCandidateAsync(
                PasswordPrincipalType.User,
                adminId,
                "old-hash",
                "StrongPass!9",
                roleTenantId,
                Arg.Any<PasswordValidationContext>(),
                true,
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());
        mutationSvc
            .MutateAdminPasswordAsync(
                admin,
                "StrongPass!9",
                Arg.Any<PasswordMutationOptions>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new PasswordMutationOutcome(
                        adminId,
                        PasswordPrincipalType.User,
                        DateTime.UtcNow,
                        null
                    )
                )
            );
        var revokedAt = new DateTimeOffset(2026, 11, 23, 12, 0, 0, TimeSpan.Zero);
        mutationSvc
            .PublishPasswordChangedSideEffectsAsync(
                PasswordPrincipalType.User,
                adminId,
                "fa@t.test",
                Arg.Any<string>(),
                "forceadmin",
                PasswordMutationKind.ForceChange,
                true,
                true,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(revokedAt);

        var sessionSvc = Substitute.For<ISessionIssuerService>();
        UserSessionIssueRequest? captured = null;
        sessionSvc
            .IssueAdminSessionAsync(
                Arg.Do<UserSessionIssueRequest>(r => captured = r),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new SessionIssueResult(
                        new TokenResponse(
                            "new-jwt",
                            "new-rt",
                            DateTime.UtcNow.AddHours(1),
                            RequireMfaEnrollment: true
                        ),
                        null,
                        null,
                        false
                    )
                )
            );

        var handler = new ForceChangePasswordCommandHandler(
            currentUser,
            _adminRepo,
            _refreshRepo,
            Substitute.For<IPasswordHasher>(),
            Substitute.For<ITenantPasswordValidator>(),
            _adminSec,
            _permCache,
            _jwtService,
            Substitute.For<ISubscriptionStatusProvider>(),
            _uow,
            _audit,
            _mapper,
            _l,
            NullLogger<ForceChangePasswordCommandHandler>.Instance,
            Substitute.For<IAccountRevocationCache>(),
            _policySvc,
            _passkeyRepo,
            mutationSvc,
            sessionSvc
        );

        var res = await handler.Handle(
            new ForceChangePasswordCommand("StrongPass!9", "StrongPass!9"),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        res.Value.RequireMfaEnrollment.Should().BeTrue();
        await mutationSvc
            .Received(1)
            .MutateAdminPasswordAsync(
                admin,
                "StrongPass!9",
                Arg.Is<PasswordMutationOptions>(o =>
                    o.Kind == PasswordMutationKind.ForceChange
                    && !o.CommitUnitOfWork
                    && !o.RevokeAllSessions
                ),
                Arg.Any<CancellationToken>()
            );
        captured.Should().NotBeNull();
        captured!.ForceMustChangePasswordFalse.Should().BeTrue();
        captured.PolicyTenantIdOverride.Should().Be(roleTenantId);
        captured.IssuedAtUtc.Should().Be(revokedAt.AddMilliseconds(5));
    }

    [Fact]
    public async Task SessionCeilingOverride_RefreshExpiryCheck_And_SwitchTenantGuards_ShouldEnforcePolicy()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "sw",
            Email = "sw@t.test",
            TenantId = tenantId,
            IsActive = true,
            IsAccountActivated = true,
        };
        var issuer = CreateIssuer();
        _policySvc
            .GetEffectivePolicyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(Policy(refreshDays: 7, require2Fa: true));

        var ceiling = DateTime.UtcNow.AddHours(6);
        var capped = await issuer.IssueAdminSessionAsync(
            new UserSessionIssueRequest(
                admin,
                admin,
                StaySignedIn: true,
                AbsoluteExpiresAtOverride: ceiling
            )
        );
        capped.IsSuccess.Should().BeTrue();
        capped.Value.IssuedRefreshToken!.AbsoluteExpiresAt.Should().Be(ceiling);
        capped.Value.IssuedRefreshToken.ExpiresAt.Should().Be(ceiling);

        var sessionMock = Substitute.For<ISessionIssuerService>();
        UserSessionIssueRequest? refreshReq = null;
        sessionMock
            .IssueAdminSessionAsync(
                Arg.Do<UserSessionIssueRequest>(r => refreshReq = r),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new SessionIssueResult(
                        new TokenResponse(
                            "j",
                            "r",
                            DateTime.UtcNow.AddMinutes(30),
                            MustChangePassword: true
                        ),
                        null,
                        null,
                        false
                    )
                )
            );
        var rt = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = adminId,
            Token = "rt-1",
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(1),
        };
        _refreshRepo.GetByTokenAsync("rt-1", Arg.Any<CancellationToken>()).Returns(rt);
        _adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        var refreshHandler = new RefreshTokenCommandHandler(
            _refreshRepo,
            _adminRepo,
            _userRepo,
            _jwtService,
            _uow,
            _adminSec,
            _permCache,
            _revCache,
            Substitute.For<ISubscriptionStatusProvider>(),
            _l,
            _mapper,
            null,
            sessionMock
        );
        var refRes = await refreshHandler.Handle(
            new RefreshTokenCommand("rt-1", "dev", "1.1.1.1", ExpectedPrincipalType: "user"),
            CancellationToken.None
        );
        refRes.IsSuccess.Should().BeTrue();
        refreshReq!.CheckPasswordExpiry.Should().BeTrue();

        var memberships = Substitute.For<ITenantMembershipRepository>();
        var idEnc = Substitute.For<IIdEncryptionService>();
        var pub = Substitute.For<AstraFlow.Mediator.IPublisher>();
        var cu = Substitute.For<ICurrentUser>();
        cu.Id.Returns(adminId);
        cu.IsImpersonating.Returns(true);
        idEnc.TryDecrypt("enc-t").Returns(tenantId);
        memberships
            .ExistsActiveAsync(adminId, tenantId, Arg.Any<CancellationToken>())
            .Returns(true);
        _adminRepo
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(admin);

        var switchHandler =
            new Identity.Application.Commands.IdentityContext.SwitchTenantContextCommandHandler(
                memberships,
                cu,
                idEnc,
                pub,
                _l,
                _policySvc,
                _adminRepo,
                _passkeyRepo
            );
        var impRes = await switchHandler.Handle(
            new Identity.Application.Commands.IdentityContext.SwitchTenantContextCommand("enc-t"),
            CancellationToken.None
        );
        impRes.Error.Code.Should().Be(ErrorCodes.ImpersonationWriteForbidden);

        cu.IsImpersonating.Returns(false);
        var mfaRes = await switchHandler.Handle(
            new Identity.Application.Commands.IdentityContext.SwitchTenantContextCommand("enc-t"),
            CancellationToken.None
        );
        mfaRes.Error.Code.Should().Be(ErrorCodes.MfaEnrollmentRequired);
    }
}
