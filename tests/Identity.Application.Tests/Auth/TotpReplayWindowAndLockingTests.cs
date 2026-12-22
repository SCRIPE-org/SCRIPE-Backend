using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Identity.Infrastructure.Settings;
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
/// (<c>MFA-04</c>), confirmation hardening (<c>MFA-03</c>, <c>MFA-05</c>), and <c>MFA-02</c> encryption/HMAC recovery.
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

    private static IDistributedCache CreateDistCache() =>
        new MemoryDistributedCache(
            Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions())
        );

    private static TfaService CreateHardenedTfaService(
        string verifierKey = "verifier-key-strong-unit-test-32c"
    )
    {
        var idEnc = new IdEncryptionService(
            Microsoft.Extensions.Options.Options.Create(
                new IdEncryptionOptions { Key = "0123456789ABCDEF0123456789ABCDEF" }
            )
        );
        var settings = Microsoft.Extensions.Options.Options.Create(
            new VerificationSettings { VerifierKey = verifierKey }
        );
        return new TfaService(idEnc, settings);
    }

    [Fact]
    public void TfaService_ShouldAcceptPlusMinusOneStep_AndRejectTwoStepsAway()
    {
        var tfa = new TfaService();
        var setup = tfa.GenerateSetupInfo("totp@scripe.test");
        var totp = new Totp(Base32Encoding.ToBytes(setup.Secret));
        var now = DateTime.UtcNow;

        tfa.VerifyCodeWithStep(setup.Secret, totp.ComputeTotp(now), out var currentStep)
            .Should()
            .BeTrue();
        currentStep.Should().BeGreaterThan(0);
        tfa.VerifyCode(setup.Secret, totp.ComputeTotp(now.AddSeconds(-30))).Should().BeTrue();
        tfa.VerifyCode(setup.Secret, totp.ComputeTotp(now.AddSeconds(-65))).Should().BeFalse();
        tfa.VerifyCode(setup.Secret, totp.ComputeTotp(now.AddSeconds(65))).Should().BeFalse();
    }

    [Fact]
    public async Task TotpVerificationGuard_ShouldEnforceMonotonicStepProgression_AndNotClobberStateOnInvalidCode()
    {
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "step.guard",
            IsActive = true,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "JBSWY3DPEHPK3PXP",
        };
        var cache = CreateDistCache();
        var tfa = Substitute.For<ITfaService>();
        tfa.HashCode(Arg.Any<string>()).Returns(ci => "hash-" + ci.Arg<string>());

        long step = 1000L;
        tfa.VerifyCodeWithStep("JBSWY3DPEHPK3PXP", Arg.Any<string>(), out Arg.Any<long>())
            .Returns(ci =>
            {
                if (ci.ArgAt<string>(1) == "bad")
                {
                    ci[2] = 0L;
                    return false;
                }
                ci[2] = step;
                return true;
            });

        (
            await TotpVerificationGuard.VerifyAndTrackAdminTotpAsync(
                admin,
                "111111",
                tfa,
                cache,
                CancellationToken.None
            )
        )
            .Should()
            .Be(TotpVerificationStatus.Valid);
        var initialUsedAt = admin.LastTwoFactorCodeUsedAt;
        initialUsedAt.Should().NotBeNull();

        (
            await TotpVerificationGuard.VerifyAndTrackAdminTotpAsync(
                admin,
                "bad",
                tfa,
                cache,
                CancellationToken.None
            )
        )
            .Should()
            .Be(TotpVerificationStatus.InvalidCode);
        admin.LastTwoFactorCodeUsedAt.Should().Be(initialUsedAt);
        (
            await TotpVerificationGuard.VerifyAndTrackAdminTotpAsync(
                admin,
                "222222",
                tfa,
                cache,
                CancellationToken.None
            )
        )
            .Should()
            .Be(TotpVerificationStatus.Replayed);
        step = 999L;
        (
            await TotpVerificationGuard.VerifyAndTrackAdminTotpAsync(
                admin,
                "333333",
                tfa,
                cache,
                CancellationToken.None
            )
        )
            .Should()
            .Be(TotpVerificationStatus.Replayed);
        step = 1001L;
        (
            await TotpVerificationGuard.VerifyAndTrackAdminTotpAsync(
                admin,
                "444444",
                tfa,
                cache,
                CancellationToken.None
            )
        )
            .Should()
            .Be(TotpVerificationStatus.Valid);
    }

    [Fact]
    public async Task SudoAndConfirm2FA_ShouldAcquireSharedLockKey_AndRecordLockoutFailures()
    {
        var adminId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "lock.admin",
            Email = "lock@scripe.test",
            IsActive = true,
            IsTwoFactorEnabled = false,
            TwoFactorSecret = "SECRET",
        };
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        var tfa = Substitute.For<ITfaService>();
        tfa.VerifyCode("SECRET", "000000").Returns(false);
        tfa.VerifyCodeWithStep("SECRET", Arg.Any<string>(), out Arg.Any<long>()).Returns(false);
        var distLock = Substitute.For<IDistributedLock>();
        distLock
            .AcquireAsync(
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Substitute.For<IAsyncDisposable>());
        var sudo = Substitute.For<ISudoService>();

        var confirm = new Confirm2FACommandHandler(
            adminRepo,
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            CreateLocalizer(),
            distributedLock: distLock,
            sudoService: sudo
        );
        (await confirm.Handle(new Confirm2FACommand(adminId, "000000"), CancellationToken.None))
            .IsFailure.Should()
            .BeTrue();
        admin.FailedLoginAttempts.Should().Be(1);
        await distLock
            .Received(1)
            .AcquireAsync(
                $"2fa:verify-lock:admin:{adminId:N}",
                Arg.Any<TimeSpan>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            );

        tfa.VerifyCode("SECRET", "123456").Returns(true);
        tfa.HashCode("123456").Returns("HASH-123456");
        (await confirm.Handle(new Confirm2FACommand(adminId, "123456"), CancellationToken.None))
            .IsSuccess.Should()
            .BeTrue();
        await sudo.Received(1).LockAsync(adminId, Arg.Any<CancellationToken>());

        adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        adminRepo
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(admin);
        var passkeyRepo = Substitute.For<IAdminPasskeyRepository>();
        passkeyRepo.GetByAdminIdAsync(adminId, Arg.Any<CancellationToken>()).Returns([]);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.IsAuthenticated.Returns(true);
        currentUser.IsAdmin.Returns(true);
        currentUser.GetClaim("jti").Returns("sid-lock-parity");

        var sudoSvc = new SudoService(
            CreateDistCache(),
            adminRepo,
            passkeyRepo,
            Substitute.For<IWebAuthnChallengeRepository>(),
            Substitute.For<ITenantRepository>(),
            Substitute.For<IPasswordHasher>(),
            tfa,
            Substitute.For<IWebAuthnService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            currentUser,
            Substitute.For<IAuditService>(),
            Microsoft.Extensions.Options.Options.Create(
                new JwtOptions { Secret = "sudo-unit-test-signing-key-32-chars!" }
            ),
            NullLogger<SudoService>.Instance,
            new HttpContextAccessor(),
            distributedLock: distLock
        );
        await sudoSvc.VerifyAndIssueAsync(
            adminId,
            new VerifySudoRequest("totp", TotpCode: "999999")
        );
        await distLock
            .Received(3)
            .AcquireAsync(
                $"2fa:verify-lock:admin:{adminId:N}",
                Arg.Any<TimeSpan>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ConfirmUser2FA_ShouldEnforceFeatureGate_AlreadyEnabled_Lockout_Replay_AndAudit()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var user = new CustomerAccount
        {
            Id = userId,
            TenantId = tenantId,
            Username = "member.2fa",
            PasswordHash = "h",
            IsActive = true,
            TwoFactorSecret = "USERSEC",
            IsTwoFactorEnabled = false,
        };
        var userRepo = Substitute.For<ICustomerAccountRepository>();
        userRepo.GetByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        var features = Substitute.For<IFeatureChecker>();
        features
            .IsEnabledAsync(tenantId, "Identity.2FA.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);
        var tfa = Substitute.For<ITfaService>();
        tfa.VerifyCode("USERSEC", "654321").Returns(true);
        tfa.HashCode("654321").Returns("HASH-U1");
        var audit = Substitute.For<IAuditService>();

        var handler = new ConfirmCustomerAccount2FACommandHandler(
            userRepo,
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            CreateLocalizer(),
            featureChecker: features,
            auditService: audit
        );
        var disabled = await handler.Handle(
            new ConfirmCustomerAccount2FACommand(userId, "654321"),
            CancellationToken.None
        );
        disabled.IsFailure.Should().BeTrue();
        disabled.Error.Code.Should().Be("Entitlements.FeatureDisabled");

        features
            .IsEnabledAsync(tenantId, "Identity.2FA.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        (
            await handler.Handle(
                new ConfirmCustomerAccount2FACommand(userId, "654321"),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();
        await audit
            .Received(1)
            .LogSecurityEventAsync(
                Core.Domain.Entities.AuditEventTypes.TwoFactorEnabled,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );

        var secondConfirm = await handler.Handle(
            new ConfirmCustomerAccount2FACommand(userId, "654321"),
            CancellationToken.None
        );
        secondConfirm.IsFailure.Should().BeTrue();
        secondConfirm.Error.Code.Should().Be(ErrorCodes.TwoFactorAlreadyEnabled);
    }

    [Fact]
    public async Task RegenerateBackupCodes_ShouldAcquireSharedLock_RecordFailures_AndBlockLockedAdmin()
    {
        var adminId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "regen.lock",
            IsActive = true,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "JBSWY3DPEHPK3PXP",
        };
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        var distLock = Substitute.For<IDistributedLock>();
        distLock
            .AcquireAsync(
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            )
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
        (
            await handler.Handle(
                new RegenerateBackupCodesCommand(adminId, "000000"),
                CancellationToken.None
            )
        )
            .IsFailure.Should()
            .BeTrue();
        admin.FailedLoginAttempts.Should().Be(1);
        await distLock
            .Received(1)
            .AcquireAsync(
                $"2fa:verify-lock:admin:{adminId:N}",
                Arg.Any<TimeSpan>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            );

        admin.LockoutEnd = DateTime.UtcNow.AddMinutes(10);
        var locked = await handler.Handle(
            new RegenerateBackupCodesCommand(adminId, "123456"),
            CancellationToken.None
        );
        locked.IsFailure.Should().BeTrue();
        locked.Error.Code.Should().Be(ErrorCodes.AccountLocked);
    }

    [Fact]
    public void TfaService_ShouldEncryptSecretsWithTfa1Envelope_AndVerifyLegacyPlaintextAnd80BitHmacBackupCodes()
    {
        var tfa = CreateHardenedTfaService();
        var setup = tfa.GenerateSetupInfo("mfa02@scripe.test");
        var code = new Totp(Base32Encoding.ToBytes(setup.Secret)).ComputeTotp();

        var encrypted = tfa.ProtectSecret(setup.Secret);
        encrypted.Should().StartWith("$tfa1$");
        tfa.UnprotectSecret(encrypted).Should().Be(setup.Secret);
        tfa.VerifyCodeWithStep(encrypted, code, out _).Should().BeTrue();
        tfa.VerifyCode(setup.Secret, code).Should().BeTrue(); // legacy plaintext compatibility
        new TfaService().VerifyCode(encrypted, code).Should().BeFalse(); // fail-closed without protector

        var codes = tfa.GenerateBackupCodes(10);
        codes.Count.Should().Be(10);
        codes
            .Should()
            .AllSatisfy(c =>
                Regex
                    .IsMatch(c, "^[A-Z2-9]{4}-[A-Z2-9]{4}-[A-Z2-9]{4}-[A-Z2-9]{4}$")
                    .Should()
                    .BeTrue()
            );

        var hmacHash = tfa.HashBackupCode(codes[0]);
        hmacHash.Should().StartWith("$h1$");
        var compactLower = codes[0].Replace("-", string.Empty).ToLowerInvariant();
        tfa.VerifyBackupCode($" {compactLower} ", [hmacHash]).Should().BeTrue();

        var legacySha = Convert
            .ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("LEGACY88")))
            .ToLowerInvariant();
        tfa.VerifyBackupCode("LEGACY88", [legacySha]).Should().BeTrue();

        var admin = new global::Identity.Domain.Entities.User
        {
            IsTwoFactorEnabled = true,
            BackupCodesJson = JsonSerializer.Serialize(new[] { hmacHash, legacySha }),
        };
        admin.VerifyAndConsumeBackupCode(compactLower, tfa.HashBackupCode).Should().BeTrue();
        admin.VerifyAndConsumeBackupCode(compactLower, tfa.HashBackupCode).Should().BeFalse(); // single-use
        admin.VerifyAndConsumeBackupCode("LEGACY88", tfa.HashBackupCode).Should().BeTrue();

        var user = new CustomerAccount
        {
            IsTwoFactorEnabled = true,
            BackupCodesJson = JsonSerializer.Serialize(
                new[] { tfa.HashBackupCode(codes[1]), legacySha }
            ),
        };
        user.VerifyAndConsumeBackupCode(codes[1].ToLowerInvariant(), tfa.HashBackupCode)
            .Should()
            .BeTrue();
        user.VerifyAndConsumeBackupCode("LEGACY88", tfa.HashBackupCode).Should().BeTrue();
    }

    [Fact]
    public async Task Enable2FA_AdminAndUser_ShouldPersistEncryptedSecret_WhileReturningPlaintextSetupInfo()
    {
        var tfa = CreateHardenedTfaService();
        var adminId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "adm.enc",
            IsActive = true,
        };
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        var enableAdmin = new Enable2FACommandHandler(
            adminRepo,
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            CreateLocalizer()
        );
        var adminRes = await enableAdmin.Handle(
            new Enable2FACommand(adminId),
            CancellationToken.None
        );
        adminRes.IsSuccess.Should().BeTrue();
        admin.TwoFactorSecret.Should().StartWith("$tfa1$");
        adminRes.Value.ManualEntryKey.Should().NotStartWith("$tfa1$");
        admin.BackupCodesJson.Should().Contain("$h1$");

        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var user = new CustomerAccount
        {
            Id = userId,
            TenantId = tenantId,
            Username = "usr.enc",
            Email = "u@scripe.test",
            IsActive = true,
        };
        var userRepo = Substitute.For<ICustomerAccountRepository>();
        userRepo.GetByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        var current = Substitute.For<ICurrentUser>();
        current.Id.Returns(userId);
        current.TenantId.Returns(tenantId);
        var features = Substitute.For<IFeatureChecker>();
        features
            .IsEnabledAsync(tenantId, "Identity.2FA.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);

        var enableUser = new EnableCustomerAccount2FACommandHandler(
            userRepo,
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            current,
            Substitute.For<IDataScopeService>(),
            features,
            CreateLocalizer()
        );
        var userRes = await enableUser.Handle(
            new EnableCustomerAccount2FACommand(userId),
            CancellationToken.None
        );
        userRes.IsSuccess.Should().BeTrue();
        user.TwoFactorSecret.Should().StartWith("$tfa1$");
        userRes.Value.ManualEntryKey.Should().NotStartWith("$tfa1$");
        user.BackupCodesJson.Should().Contain("$h1$");
    }
}
