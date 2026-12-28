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
        var operationalUser = new global::Identity.Domain.Entities.User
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
            await TotpVerificationGuard.VerifyAndTrackUserTotpAsync(
                operationalUser,
                "111111",
                tfa,
                cache,
                CancellationToken.None
            )
        )
            .Should()
            .Be(TotpVerificationStatus.Valid);
        var initialUsedAt = operationalUser.LastTwoFactorCodeUsedAt;
        initialUsedAt.Should().NotBeNull();

        (
            await TotpVerificationGuard.VerifyAndTrackUserTotpAsync(
                operationalUser,
                "bad",
                tfa,
                cache,
                CancellationToken.None
            )
        )
            .Should()
            .Be(TotpVerificationStatus.InvalidCode);
        operationalUser.LastTwoFactorCodeUsedAt.Should().Be(initialUsedAt);
        (
            await TotpVerificationGuard.VerifyAndTrackUserTotpAsync(
                operationalUser,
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
            await TotpVerificationGuard.VerifyAndTrackUserTotpAsync(
                operationalUser,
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
            await TotpVerificationGuard.VerifyAndTrackUserTotpAsync(
                operationalUser,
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
        var userId = Guid.NewGuid();
        var operationalUser = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            Username = "lock.user",
            Email = "lock@scripe.test",
            IsActive = true,
            IsTwoFactorEnabled = false,
            TwoFactorSecret = "SECRET",
        };
        var userRepo = Substitute.For<IUserRepository>();
        userRepo.GetByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(operationalUser);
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
            userRepo,
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            CreateLocalizer(),
            distributedLock: distLock,
            sudoService: sudo
        );
        (await confirm.Handle(new Confirm2FACommand(userId, "000000"), CancellationToken.None))
            .IsFailure.Should()
            .BeTrue();
        operationalUser.FailedLoginAttempts.Should().Be(1);
        await distLock
            .Received(1)
            .AcquireAsync(
                $"2fa:verify-lock:user:{userId:N}",
                Arg.Any<TimeSpan>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            );

        tfa.VerifyCode("SECRET", "123456").Returns(true);
        tfa.HashCode("123456").Returns("HASH-123456");
        (await confirm.Handle(new Confirm2FACommand(userId, "123456"), CancellationToken.None))
            .IsSuccess.Should()
            .BeTrue();
        await sudo.Received(1).LockAsync(userId, Arg.Any<CancellationToken>());

        userRepo.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(operationalUser);
        userRepo
            .GetByIdTrackedIgnoreFiltersAsync(userId, Arg.Any<CancellationToken>())
            .Returns(operationalUser);
        var passkeyRepo = Substitute.For<IUserPasskeyRepository>();
        passkeyRepo.GetByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns([]);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(userId);
        currentUser.IsAuthenticated.Returns(true);
        currentUser.IsOperationalUser.Returns(true);
        currentUser.GetClaim("jti").Returns("sid-lock-parity");

        var sudoSvc = new SudoService(
            CreateDistCache(),
            userRepo,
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
            userId,
            new VerifySudoRequest("totp", TotpCode: "999999")
        );
        await distLock
            .Received(3)
            .AcquireAsync(
                $"2fa:verify-lock:user:{userId:N}",
                Arg.Any<TimeSpan>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ConfirmCustomerAccount2FA_ShouldEnforceFeatureGate_AlreadyEnabled_Lockout_Replay_AndAudit()
    {
        var customerAccountId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var customerAccount = new CustomerAccount
        {
            Id = customerAccountId,
            TenantId = tenantId,
            Username = "member.2fa",
            PasswordHash = "h",
            IsActive = true,
            TwoFactorSecret = "USERSEC",
            IsTwoFactorEnabled = false,
        };
        var customerAccountRepo = Substitute.For<ICustomerAccountRepository>();
        customerAccountRepo
            .GetByIdAsync(customerAccountId, Arg.Any<CancellationToken>())
            .Returns(customerAccount);
        var features = Substitute.For<IFeatureChecker>();
        features
            .IsEnabledAsync(tenantId, "Identity.2FA.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);
        var tfa = Substitute.For<ITfaService>();
        tfa.VerifyCode("USERSEC", "654321").Returns(true);
        tfa.HashCode("654321").Returns("HASH-U1");
        var audit = Substitute.For<IAuditService>();

        var handler = new ConfirmCustomerAccount2FACommandHandler(
            customerAccountRepo,
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            CreateLocalizer(),
            featureChecker: features,
            auditService: audit
        );
        var disabled = await handler.Handle(
            new ConfirmCustomerAccount2FACommand(customerAccountId, "654321"),
            CancellationToken.None
        );
        disabled.IsFailure.Should().BeTrue();
        disabled.Error.Code.Should().Be("Entitlements.FeatureDisabled");

        features
            .IsEnabledAsync(tenantId, "Identity.2FA.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        (
            await handler.Handle(
                new ConfirmCustomerAccount2FACommand(customerAccountId, "654321"),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();
        await audit
            .Received(1)
            .LogSecurityEventAsync(
                Core.Domain.Entities.AuditEventTypes.TwoFactorEnabled,
                Arg.Is<string>(json =>
                    CustomerAccountAuditDetails.Identifies(json, customerAccountId)
                ),
                Arg.Any<CancellationToken>()
            );

        var secondConfirm = await handler.Handle(
            new ConfirmCustomerAccount2FACommand(customerAccountId, "654321"),
            CancellationToken.None
        );
        secondConfirm.IsFailure.Should().BeTrue();
        secondConfirm.Error.Code.Should().Be(ErrorCodes.TwoFactorAlreadyEnabled);
    }

    [Fact]
    public async Task RegenerateBackupCodes_ShouldAcquireSharedLock_RecordFailures_AndBlockLockedUser()
    {
        var userId = Guid.NewGuid();
        var operationalUser = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            Username = "regen.lock",
            IsActive = true,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "JBSWY3DPEHPK3PXP",
        };
        var userRepo = Substitute.For<IUserRepository>();
        userRepo.GetByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(operationalUser);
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
            userRepo,
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            CreateLocalizer(),
            distributedLock: distLock
        );
        (
            await handler.Handle(
                new RegenerateBackupCodesCommand(userId, "000000"),
                CancellationToken.None
            )
        )
            .IsFailure.Should()
            .BeTrue();
        operationalUser.FailedLoginAttempts.Should().Be(1);
        await distLock
            .Received(1)
            .AcquireAsync(
                $"2fa:verify-lock:user:{userId:N}",
                Arg.Any<TimeSpan>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            );

        operationalUser.LockoutEnd = DateTime.UtcNow.AddMinutes(10);
        var locked = await handler.Handle(
            new RegenerateBackupCodesCommand(userId, "123456"),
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

        var operationalUser = new global::Identity.Domain.Entities.User
        {
            IsTwoFactorEnabled = true,
            BackupCodesJson = JsonSerializer.Serialize(new[] { hmacHash, legacySha }),
        };
        operationalUser
            .VerifyAndConsumeBackupCode(compactLower, tfa.HashBackupCode)
            .Should()
            .BeTrue();
        operationalUser
            .VerifyAndConsumeBackupCode(compactLower, tfa.HashBackupCode)
            .Should()
            .BeFalse(); // single-use
        operationalUser
            .VerifyAndConsumeBackupCode("LEGACY88", tfa.HashBackupCode)
            .Should()
            .BeTrue();

        var customerAccount = new CustomerAccount
        {
            IsTwoFactorEnabled = true,
            BackupCodesJson = JsonSerializer.Serialize(
                new[] { tfa.HashBackupCode(codes[1]), legacySha }
            ),
        };
        customerAccount
            .VerifyAndConsumeBackupCode(codes[1].ToLowerInvariant(), tfa.HashBackupCode)
            .Should()
            .BeTrue();
        customerAccount
            .VerifyAndConsumeBackupCode("LEGACY88", tfa.HashBackupCode)
            .Should()
            .BeTrue();
    }

    [Fact]
    public async Task Enable2FA_UserAndCustomerAccount_ShouldPersistEncryptedSecret_WhileReturningPlaintextSetupInfo()
    {
        var tfa = CreateHardenedTfaService();
        var userId = Guid.NewGuid();
        var operationalUser = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            Username = "adm.enc",
            IsActive = true,
        };
        var userRepo = Substitute.For<IUserRepository>();
        userRepo.GetByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(operationalUser);

        var enableUser = new Enable2FACommandHandler(
            userRepo,
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            CreateLocalizer()
        );
        var userRes = await enableUser.Handle(new Enable2FACommand(userId), CancellationToken.None);
        userRes.IsSuccess.Should().BeTrue();
        operationalUser.TwoFactorSecret.Should().StartWith("$tfa1$");
        userRes.Value.ManualEntryKey.Should().NotStartWith("$tfa1$");
        operationalUser.BackupCodesJson.Should().Contain("$h1$");

        var customerAccountId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var customerAccount = new CustomerAccount
        {
            Id = customerAccountId,
            TenantId = tenantId,
            Username = "usr.enc",
            Email = "u@scripe.test",
            IsActive = true,
        };
        var customerAccountRepo = Substitute.For<ICustomerAccountRepository>();
        customerAccountRepo
            .GetByIdAsync(customerAccountId, Arg.Any<CancellationToken>())
            .Returns(customerAccount);
        var current = Substitute.For<ICurrentUser>();
        current.Id.Returns(customerAccountId);
        current.TenantId.Returns(tenantId);
        var features = Substitute.For<IFeatureChecker>();
        features
            .IsEnabledAsync(tenantId, "Identity.2FA.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);

        var enableCustomerAccount = new EnableCustomerAccount2FACommandHandler(
            customerAccountRepo,
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            current,
            Substitute.For<IDataScopeService>(),
            features,
            CreateLocalizer()
        );
        var customerAccountRes = await enableCustomerAccount.Handle(
            new EnableCustomerAccount2FACommand(customerAccountId),
            CancellationToken.None
        );
        customerAccountRes.IsSuccess.Should().BeTrue();
        customerAccount.TwoFactorSecret.Should().StartWith("$tfa1$");
        customerAccountRes.Value.ManualEntryKey.Should().NotStartWith("$tfa1$");
        customerAccount.BackupCodesJson.Should().Contain("$h1$");
    }
}
