using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Cross-flow regression tests covering anonymous/custom-domain relay logout JTI + Sudo eviction,
/// switched-workspace admin lookup across 2FA/password/dossier commands, delegated 2FA reset,
/// fail-closed revoked refresh tokens on forced password change, and full session-fleet Sudo lock.
/// </summary>
public sealed class CrossFlowLogoutAndMultiWorkspaceMfaTests
{
    [Fact]
    public async Task AnonymousRelayLogout_ShouldBlacklistBoundSessionJti_AndEvictSessionSudoTicket()
    {
        var adminId = Guid.NewGuid();
        var admin = CreateActiveAdmin(adminId);
        var revCache = new CrossFlowRevocationTestHarness();
        var sudo = revCache.CreateSudoWithSession(adminId, admin, "jti-bff-relay-1");

        var elevated = await sudo.VerifyAndIssueAsync(
            adminId,
            new VerifySudoRequest("password", Password: "Old!Pass1")
        );
        elevated.IsSuccess.Should().BeTrue();

        var tokenId = Guid.NewGuid();
        await revCache.BindSessionJtiAsync(tokenId, "jti-bff-relay-1", TimeSpan.FromMinutes(30));

        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        refreshRepo
            .GetByTokenAsync("relay-rt-1", Arg.Any<CancellationToken>())
            .Returns(
                new RefreshToken
                {
                    Id = tokenId,
                    UserId = adminId,
                    Token = "hashed-relay-rt-1",
                }
            );
        refreshRepo
            .TryRevokeAsync(
                tokenId,
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => ci.Arg<Func<CancellationToken, Task<bool>>>()(CancellationToken.None));

        // Anonymous BFF relay logout: currentUser is null (no Authorization: Bearer header).
        var logoutHandler = new RevokeRefreshTokenCommandHandler(
            refreshRepo,
            uow,
            Substitute.For<IAdminPermissionCache>(),
            revCache,
            currentUser: null,
            jwtService: null,
            sudoService: sudo
        );

        var result = await logoutHandler.Handle(
            new RevokeRefreshTokenCommand("relay-rt-1"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        (await revCache.IsJtiRevokedAsync("jti-bff-relay-1")).Should().BeTrue();
        (await sudo.ValidateCurrentSessionElevationAsync(adminId, elevated.Value.SudoToken))
            .IsValid.Should()
            .BeFalse();
        (await sudo.GetStatusAsync(adminId)).IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task SwitchedWorkspaceAdmin_ShouldNotHit404_Across2FaAndDossierHandlers()
    {
        var adminId = Guid.NewGuid();
        var admin = CreateActiveAdmin(adminId);
        admin.TenantId = Guid.NewGuid(); // Home tenant differs from active switched tenant!

        // Ambient query filter hides GetByIdAsync (returns null), while IgnoreFilters finds admin.
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .GetByIdAsync(adminId, Arg.Any<CancellationToken>())
            .Returns((global::Identity.Domain.Entities.User?)null);
        adminRepo
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(admin);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.IsImpersonating.Returns(false);

        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(c => (string)c[0]);
        var tfa = Substitute.For<ITfaService>();
        tfa.GenerateSetupInfo(Arg.Any<string>())
            .Returns(new TfaSetupResult("SECRET-NEW", "qr-data", "SECRET-NEW"));
        tfa.GenerateBackupCodes(10).Returns(["CODE-1", "CODE-2"]);
        tfa.HashBackupCode(Arg.Any<string>()).Returns(c => $"H-{c[0]}");
        tfa.HashCode(Arg.Any<string>()).Returns(c => $"HC-{c[0]}");
        tfa.ProtectSecret("SECRET-NEW").Returns("ENC-SECRET-NEW");
        tfa.VerifyCode(Arg.Any<string>(), "123456").Returns(true);
        tfa.VerifyCodeWithStep(Arg.Any<string>(), "123456", out Arg.Any<long>())
            .Returns(ci =>
            {
                ci[2] = 100L;
                return true;
            });
        tfa.VerifyCodeWithStep(Arg.Any<string>(), "654321", out Arg.Any<long>())
            .Returns(ci =>
            {
                ci[2] = 101L;
                return true;
            });

        var enableHandler = new Enable2FACommandHandler(
            adminRepo,
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            l,
            currentUser: currentUser
        );
        (await enableHandler.Handle(new Enable2FACommand(adminId), CancellationToken.None))
            .IsSuccess.Should()
            .BeTrue();

        var confirmHandler = new Confirm2FACommandHandler(
            adminRepo,
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            l,
            currentUser: currentUser
        );
        (
            await confirmHandler.Handle(
                new Confirm2FACommand(adminId, "123456"),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();

        var regenHandler = new RegenerateBackupCodesCommandHandler(
            adminRepo,
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            l,
            currentUser: currentUser
        );
        (
            await regenHandler.Handle(
                new RegenerateBackupCodesCommand(adminId, "654321"),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();

        var emailSender = Substitute.For<IEmailSender>();
        emailSender.ForRole(Arg.Any<EmailSenderRole>()).Returns(emailSender);
        var otp = Substitute.For<IOtpService>();
        otp.CanSendOtpAsync(Arg.Any<string>(), Arg.Any<OtpPurpose>(), Arg.Any<CancellationToken>())
            .Returns(new OtpSendCheckResult(true, null, null));
        otp.GenerateOtpAsync(
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<OtpPurpose>(),
                Arg.Any<CancellationToken>()
            )
            .Returns("654321");

        var dossierHandler = new SendAccountDossierVerificationCommandHandler(
            adminRepo,
            otp,
            emailSender,
            l,
            NullLogger<SendAccountDossierVerificationCommandHandler>.Instance,
            currentUser
        );
        (
            await dossierHandler.Handle(
                new SendAccountDossierVerificationCommand(
                    adminId,
                    TargetEmail: "new@scripe.test",
                    Mode: "email"
                ),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();
    }

    [Fact]
    public async Task DelegatedDisable2FA_ShouldNotDemandTargetLostTotp_OrLockOutTarget()
    {
        var callerId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var target = CreateActiveAdmin(targetId);
        target.TenantId = tenantId;
        target.IsTwoFactorEnabled = true;
        target.TwoFactorSecret = "LOST-SECRET";

        var caller = Substitute.For<ICurrentUser>();
        caller.Id.Returns(callerId);
        caller.IsImpersonating.Returns(false);
        caller.IsSuperAdmin.Returns(true);
        caller.Permissions.Returns(["users.update", "admins.manage", "dashboard.view"]);
        caller.HasPermission("admins.manage").Returns(true);
        caller.HasPermission("users.update").Returns(true);
        caller.HasPermissionForTenant("admins.manage", tenantId).Returns(true);
        caller.HasPermissionForTenant("users.update", tenantId).Returns(true);

        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo.GetWithRolesAsync(targetId, Arg.Any<CancellationToken>()).Returns(target);
        adminRepo
            .GetByIdTrackedIgnoreFiltersAsync(targetId, Arg.Any<CancellationToken>())
            .Returns(target);

        var sudo = Substitute.For<ISudoService>();
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(c => (string)c[0]);

        // PWD-07: self-service Disable2FA refuses targeting another admin.
        var selfDisableHandler = new Disable2FACommandHandler(
            adminRepo,
            Substitute.For<IPasswordHasher>(),
            Substitute.For<ITfaService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            l,
            currentUser: caller,
            sudoService: sudo
        );
        var selfResult = await selfDisableHandler.Handle(
            new Disable2FACommand(targetId, Password: "", TwoFactorCode: null),
            CancellationToken.None
        );
        selfResult.IsFailure.Should().BeTrue();
        selfResult.Error.Code.Should().Be(ErrorCodes.Forbidden);

        // PWD-07: delegated MFA recovery uses ResetAdminMfaCommandHandler with ceiling, scope, re-enrollment, and session revocation.
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-target").Returns(targetId);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("users.update", Arg.Any<CancellationToken>())
            .Returns([tenantId]);
        var secSvc = Substitute.For<IUserSecurityService>();
        secSvc
            .ExtractTokenData(target)
            .Returns(
                new Identity.Application.DTOs.Auth.TokenGenerationModel(
                    ["VIEWER"],
                    ["dashboard.view"],
                    tenantId,
                    null,
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    false
                )
            );
        caller.IsSystemProtectedAdmin.Returns(true);
        var emailSender = Substitute.For<IEmailSender>();
        emailSender.ForRole(Arg.Any<Core.Domain.Enums.EmailSenderRole>()).Returns(emailSender);

        var resetMfaHandler = new Identity.Application.Commands.User.ResetUserMfaCommandHandler(
            adminRepo,
            enc,
            dataScope,
            secSvc,
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IAccountRevocationCache>(),
            Substitute.For<IAuditHubSubscriptionRegistry>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            emailSender,
            caller,
            l,
            Microsoft
                .Extensions
                .Logging
                .Abstractions
                .NullLogger<Identity.Application.Commands.User.ResetUserMfaCommandHandler>
                .Instance,
            sudoService: sudo
        );
        var resetResult = await resetMfaHandler.Handle(
            new Identity.Application.Commands.User.ResetUserMfaCommand(
                "enc-target",
                "Lost authenticator"
            ),
            CancellationToken.None
        );

        resetResult.IsSuccess.Should().BeTrue();
        target.IsTwoFactorEnabled.Should().BeFalse();
        target.RequireMfaReEnrollment.Should().BeTrue();
        await sudo.Received(1).LockAsync(targetId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ForceChangePassword_ShouldFailClosed_WhenSuppliedRefreshTokenIsRevoked()
    {
        var adminId = Guid.NewGuid();
        var admin = CreateActiveAdmin(adminId);
        admin.MustChangePassword = true;

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.IsImpersonating.Returns(false);

        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(admin);
        adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        refreshRepo
            .GetByTokenAsync("revoked-rt", Arg.Any<CancellationToken>())
            .Returns(
                new RefreshToken
                {
                    Id = Guid.NewGuid(),
                    UserId = adminId,
                    Token = "revoked-hash",
                    ExpiresAt = DateTime.UtcNow.AddHours(1),
                    RevokedAt = DateTime.UtcNow.AddMinutes(-2),
                }
            );

        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Verify("New!Strong2026", admin.PasswordHash!).Returns(false);
        var pwValidator = Substitute.For<ITenantPasswordValidator>();
        pwValidator
            .ValidateAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(c => (string)c[0]);

        var handler = new ForceChangePasswordCommandHandler(
            currentUser,
            adminRepo,
            refreshRepo,
            hasher,
            pwValidator,
            Substitute.For<IUserSecurityService>(),
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<IJwtService>(),
            Substitute.For<ISubscriptionStatusProvider>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            Substitute.For<IMapper>(),
            l,
            NullLogger<ForceChangePasswordCommandHandler>.Instance
        );

        var result = await handler.Handle(
            new ForceChangePasswordCommand("New!Strong2026", "New!Strong2026", "revoked-rt"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.SessionRevoked);
    }

    [Fact]
    public async Task RevokeAllSessions_FullRevoke_ShouldLockCallerSudo()
    {
        var adminId = Guid.NewGuid();
        var sudo = Substitute.For<ISudoService>();
        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        refreshRepo
            .GetActiveByAdminIdAsync(adminId, Arg.Any<CancellationToken>())
            .Returns([
                new RefreshToken
                {
                    Id = Guid.NewGuid(),
                    UserId = adminId,
                    Token = "h-1",
                },
            ]);

        var handler = new RevokeAllSessionsCommandHandler(
            refreshRepo,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            Substitute.For<IAccountRevocationCache>(),
            Substitute.For<IAuditHubSubscriptionRegistry>(),
            sudoService: sudo
        );

        var result = await handler.Handle(
            new RevokeAllSessionsCommand(adminId, null),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeTrue();
        await sudo.Received(1).LockAsync(adminId, Arg.Any<CancellationToken>());
    }

    private static global::Identity.Domain.Entities.User CreateActiveAdmin(Guid adminId) =>
        new()
        {
            Id = adminId,
            Username = "crossflow.mfa",
            Email = "crossflow@scripe.test",
            PasswordHash = "pw-hash",
            IsActive = true,
            IsAccountActivated = true,
        };
}
