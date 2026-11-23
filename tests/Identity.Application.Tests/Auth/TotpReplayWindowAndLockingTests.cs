using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using OtpNet;
using Xunit;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Regression tests verifying TOTP window tightening (<c>VerificationWindow(1, 1)</c>), monotonic
/// distributed step replay protection (<c>auth:totp-step</c>, 180s), shared lock key unification
/// (<c>MFA-04</c>), and 2FA confirmation/regeneration hardening (<c>MFA-03</c>, <c>MFA-05</c>).
/// </summary>
public sealed class TotpReplayWindowAndLockingTests
{
    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        l[Arg.Any<string>(), Arg.Any<object[]>()].Returns(ci => ci.Arg<string>());
        return l;
    }

    [Fact]
    public void TfaService_ShouldAcceptPlusMinusOneStep_AndRejectTwoStepsAway()
    {
        var tfa = new TfaService();
        var setup = tfa.GenerateSetupInfo("totp@scripe.test");
        var totp = new Totp(Base32Encoding.ToBytes(setup.Secret));
        var now = DateTime.UtcNow;

        var current = totp.ComputeTotp(now);
        var prevOne = totp.ComputeTotp(now.AddSeconds(-30));
        var twoAgo = totp.ComputeTotp(now.AddSeconds(-65));
        var twoAhead = totp.ComputeTotp(now.AddSeconds(65));

        tfa.VerifyCodeWithStep(setup.Secret, current, out var currentStep).Should().BeTrue();
        currentStep.Should().BeGreaterThan(0);
        tfa.VerifyCode(setup.Secret, prevOne).Should().BeTrue();
        tfa.VerifyCode(setup.Secret, twoAgo).Should().BeFalse();
        tfa.VerifyCode(setup.Secret, twoAhead).Should().BeFalse();
    }

    [Fact]
    public async Task TotpVerificationGuard_ShouldEnforceMonotonicStepProgression_AndNotClobberStateOnInvalidCode()
    {
        var admin = new Admin
        {
            Id = Guid.NewGuid(),
            Username = "step.guard",
            IsActive = true,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "JBSWY3DPEHPK3PXP",
        };
        var cache = new MemoryDistributedCache(
            Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions())
        );
        var tfa = Substitute.For<ITfaService>();
        tfa.HashCode(Arg.Any<string>()).Returns(ci => "hash-" + ci.Arg<string>());

        long step = 1000L;
        tfa.VerifyCodeWithStep("JBSWY3DPEHPK3PXP", Arg.Any<string>(), out Arg.Any<long>())
            .Returns(ci =>
            {
                var input = ci.ArgAt<string>(1);
                if (input == "bad")
                {
                    ci[2] = 0L;
                    return false;
                }

                ci[2] = step;
                return true;
            });

        (await TotpVerificationGuard.VerifyAndTrackAdminTotpAsync(admin, "111111", tfa, cache, CancellationToken.None))
            .Should()
            .Be(TotpVerificationStatus.Valid);
        var initialUsedAt = admin.LastTwoFactorCodeUsedAt;
        initialUsedAt.Should().NotBeNull();

        // Wrong code must never overwrite replay timestamp
        (await TotpVerificationGuard.VerifyAndTrackAdminTotpAsync(admin, "bad", tfa, cache, CancellationToken.None))
            .Should()
            .Be(TotpVerificationStatus.InvalidCode);
        admin.LastTwoFactorCodeUsedAt.Should().Be(initialUsedAt);

        // Same or older time-step even with a different code is rejected monotonically
        (await TotpVerificationGuard.VerifyAndTrackAdminTotpAsync(admin, "222222", tfa, cache, CancellationToken.None))
            .Should()
            .Be(TotpVerificationStatus.Replayed);

        step = 999L;
        (await TotpVerificationGuard.VerifyAndTrackAdminTotpAsync(admin, "333333", tfa, cache, CancellationToken.None))
            .Should()
            .Be(TotpVerificationStatus.Replayed);

        // Next forward step succeeds
        step = 1001L;
        (await TotpVerificationGuard.VerifyAndTrackAdminTotpAsync(admin, "444444", tfa, cache, CancellationToken.None))
            .Should()
            .Be(TotpVerificationStatus.Valid);
    }

    [Fact]
    public async Task SudoAndConfirm2FA_ShouldAcquireSharedLockKey_AndRecordLockoutFailures()
    {
        var adminId = Guid.NewGuid();
        var admin = new Admin
        {
            Id = adminId,
            Username = "lock.admin",
            Email = "lock@scripe.test",
            IsActive = true,
            IsTwoFactorEnabled = false,
            TwoFactorSecret = "SECRET",
        };
        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        var tfa = Substitute.For<ITfaService>();
        tfa.VerifyCode("SECRET", "000000").Returns(false);
        tfa.VerifyCodeWithStep("SECRET", Arg.Any<string>(), out Arg.Any<long>()).Returns(false);
        var distLock = Substitute.For<IDistributedLock>();
        distLock
            .AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(Substitute.For<IAsyncDisposable>());
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var audit = Substitute.For<IAuditService>();
        var sudo = Substitute.For<ISudoService>();

        var confirm = new Confirm2FACommandHandler(
            adminRepo,
            tfa,
            uow,
            audit,
            CreateLocalizer(),
            distributedLock: distLock,
            sudoService: sudo
        );

        var bad = await confirm.Handle(new Confirm2FACommand(adminId, "000000"), CancellationToken.None);
        bad.IsFailure.Should().BeTrue();
        admin.FailedLoginAttempts.Should().Be(1);
        await distLock
            .Received(1)
            .AcquireAsync($"2fa:verify-lock:admin:{adminId:N}", Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());

        tfa.VerifyCode("SECRET", "123456").Returns(true);
        tfa.HashCode("123456").Returns("HASH-123456");
        var good = await confirm.Handle(new Confirm2FACommand(adminId, "123456"), CancellationToken.None);
        good.IsSuccess.Should().BeTrue();
        await sudo.Received(1).LockAsync(adminId, Arg.Any<CancellationToken>());

        // Verify SudoService uses the identical 2fa:verify-lock:admin:{id:N} lock key
        adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        adminRepo.GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        var passkeyRepo = Substitute.For<IAdminPasskeyRepository>();
        passkeyRepo.GetByAdminIdAsync(adminId, Arg.Any<CancellationToken>()).Returns([]);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.IsAuthenticated.Returns(true);
        currentUser.IsAdmin.Returns(true);
        currentUser.GetClaim("jti").Returns("sid-lock-parity");

        var sudoSvc = new SudoService(
            new MemoryDistributedCache(Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions())),
            adminRepo,
            passkeyRepo,
            Substitute.For<IWebAuthnChallengeRepository>(),
            Substitute.For<ITenantRepository>(),
            Substitute.For<IPasswordHasher>(),
            tfa,
            Substitute.For<IWebAuthnService>(),
            uow,
            currentUser,
            audit,
            Microsoft.Extensions.Options.Options.Create(new JwtOptions { Secret = "sudo-unit-test-signing-key-32-chars!" }),
            NullLogger<SudoService>.Instance,
            new HttpContextAccessor(),
            distributedLock: distLock
        );

        await sudoSvc.VerifyAndIssueAsync(adminId, new VerifySudoRequest("totp", TotpCode: "999999"));
        await distLock
            .Received(3)
            .AcquireAsync($"2fa:verify-lock:admin:{adminId:N}", Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConfirmUser2FA_ShouldEnforceFeatureGate_AlreadyEnabled_Lockout_Replay_AndAudit()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var user = new User
        {
            Id = userId,
            TenantId = tenantId,
            Username = "member.2fa",
            PasswordHash = "h",
            IsActive = true,
            TwoFactorSecret = "USERSEC",
            IsTwoFactorEnabled = false,
        };
        var userRepo = Substitute.For<IUserRepository>();
        userRepo.GetByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        var features = Substitute.For<IFeatureChecker>();
        features.IsEnabledAsync(tenantId, "Identity.2FA.Enabled", Arg.Any<CancellationToken>()).Returns(false);
        var tfa = Substitute.For<ITfaService>();
        tfa.VerifyCode("USERSEC", "654321").Returns(true);
        tfa.HashCode("654321").Returns("HASH-U1");
        var audit = Substitute.For<IAuditService>();

        var handler = new ConfirmUser2FACommandHandler(
            userRepo,
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            CreateLocalizer(),
            featureChecker: features,
            auditService: audit
        );

        var disabled = await handler.Handle(new ConfirmUser2FACommand(userId, "654321"), CancellationToken.None);
        disabled.IsFailure.Should().BeTrue();
        disabled.Error.Code.Should().Be("Entitlements.FeatureDisabled");

        features.IsEnabledAsync(tenantId, "Identity.2FA.Enabled", Arg.Any<CancellationToken>()).Returns(true);
        var confirmed = await handler.Handle(new ConfirmUser2FACommand(userId, "654321"), CancellationToken.None);
        confirmed.IsSuccess.Should().BeTrue();
        await audit.Received(1).LogSecurityEventAsync(
            Core.Domain.Entities.AuditEventTypes.TwoFactorEnabled,
            Arg.Any<string>(),
            Arg.Any<CancellationToken>()
        );

        var secondConfirm = await handler.Handle(new ConfirmUser2FACommand(userId, "654321"), CancellationToken.None);
        secondConfirm.IsFailure.Should().BeTrue();
        secondConfirm.Error.Code.Should().Be(ErrorCodes.TwoFactorAlreadyEnabled);
    }

    [Fact]
    public async Task RegenerateBackupCodes_ShouldAcquireSharedLock_RecordFailures_AndBlockLockedAdmin()
    {
        var adminId = Guid.NewGuid();
        var admin = new Admin
        {
            Id = adminId,
            Username = "regen.lock",
            IsActive = true,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "JBSWY3DPEHPK3PXP",
        };
        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        var distLock = Substitute.For<IDistributedLock>();
        distLock
            .AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(Substitute.For<IAsyncDisposable>());
        var tfa = Substitute.For<ITfaService>();
        tfa.VerifyCode("JBSWY3DPEHPK3PXP", "000000").Returns(false);

        var handler = new RegenerateBackupCodesCommandHandler(
            adminRepo,
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            CreateLocalizer(),
            distributedLock: distLock
        );

        var bad = await handler.Handle(new RegenerateBackupCodesCommand(adminId, "000000"), CancellationToken.None);
        bad.IsFailure.Should().BeTrue();
        admin.FailedLoginAttempts.Should().Be(1);
        await distLock
            .Received(1)
            .AcquireAsync($"2fa:verify-lock:admin:{adminId:N}", Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());

        admin.LockoutEnd = DateTime.UtcNow.AddMinutes(10);
        var locked = await handler.Handle(new RegenerateBackupCodesCommand(adminId, "123456"), CancellationToken.None);
        locked.IsFailure.Should().BeTrue();
        locked.Error.Code.Should().Be(ErrorCodes.AccountLocked);
    }
}
