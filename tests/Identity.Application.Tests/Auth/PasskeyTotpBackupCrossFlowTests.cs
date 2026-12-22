using System.Security.Claims;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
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
using Xunit;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Cross-flow security interaction tests covering Passkeys, TOTP, and Backup Codes:
/// factor-policy escalation, last-factor lockout guards across passkey removal and 2FA disable,
/// and cross-flow backup-code single-use replay prevention between Sudo and 2FA login.
/// </summary>
public sealed class PasskeyTotpBackupCrossFlowTests
{
    [Fact]
    public async Task FactorPolicyAndLastFactorGuards_ShouldPreventLockout_AndRejectDowngrades()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var passkeyId = Guid.NewGuid();
        var passkeys = new List<UserPasskey>
        {
            new()
            {
                Id = passkeyId,
                AdminId = adminId,
                CredentialId = "cred-1",
                PublicKey = "pub-1",
                DeviceName = "YubiKey 5C",
            },
        };
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "crossflow.mfa",
            Email = "mfa@scripe.test",
            PasswordHash = "pw-hash",
            IsActive = true,
            IsAccountActivated = true,
            IsSuperAdmin = true,
            IsTwoFactorEnabled = false,
            Tenant = new Tenant { Id = tenantId, IsActive = true },
        };

        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        adminRepo
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(admin);

        var passkeyRepo = Substitute.For<IAdminPasskeyRepository>();
        passkeyRepo.GetByAdminIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(_ => passkeys);

        var policySvc = Substitute.For<ISecurityPolicyService>();
        policySvc
            .GetEffectivePolicyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(CreatePolicy(tenantId, require2Fa: true));

        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Verify("Pass!1234", "pw-hash").Returns(true);

        var sudo = CreateSudo(
            adminId,
            adminRepo,
            passkeyRepo,
            policySvc,
            hasher,
            Substitute.For<ITfaService>()
        );

        // 1. Sole passkey with Require2FA and no TOTP -> cannot remove passkey, and password downgrade refused.
        var soleRemoval = await sudo.CanRemovePasskeyAsync(adminId, passkeyId);
        soleRemoval.IsFailure.Should().BeTrue();
        soleRemoval.Error.Code.Should().Be("Identity.LastCredentialLocked");

        var downgrade = await sudo.VerifyAndIssueAsync(
            adminId,
            new VerifySudoRequest("password", Password: "Pass!1234")
        );
        downgrade.IsFailure.Should().BeTrue();
        downgrade.Error.Code.Should().Be("Identity.SudoPolicyDowngradeRefused");

        // 2. Enabling TOTP satisfies Require2FA fallback -> removing the passkey is now permitted.
        admin.IsTwoFactorEnabled = true;
        admin.TwoFactorSecret = "TOTP-SECRET";
        var removalWithTotp = await sudo.CanRemovePasskeyAsync(adminId, passkeyId);
        removalWithTotp.IsSuccess.Should().BeTrue();

        // 3. SuperAdmin with BOTH passkey and TOTP still enforces PasskeyRequired (no TOTP downgrade).
        var totpDowngrade = await sudo.VerifyAndIssueAsync(
            adminId,
            new VerifySudoRequest("totp", TotpCode: "123456")
        );
        totpDowngrade.IsFailure.Should().BeTrue();
        totpDowngrade.Error.Code.Should().Be("Identity.SudoPolicyDowngradeRefused");

        // 4. Once passkeys are removed, Disable2FA MUST block disabling TOTP under Require2FA.
        passkeys.Clear();
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(c => (string)c[0]);
        var tfa = Substitute.For<ITfaService>();
        tfa.VerifyCode("TOTP-SECRET", "654321").Returns(true);
        tfa.HashCode("654321").Returns("H654321");

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.IsAdmin.Returns(true);

        var disableHandler = new Disable2FACommandHandler(
            adminRepo,
            hasher,
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            l,
            currentUser: currentUser,
            securityPolicyService: policySvc,
            passkeyRepository: passkeyRepo
        );

        var disableBlocked = await disableHandler.Handle(
            new Disable2FACommand(adminId, "Pass!1234", "654321"),
            CancellationToken.None
        );
        disableBlocked.IsFailure.Should().BeTrue();
        admin.IsTwoFactorEnabled.Should().BeTrue();
    }

    [Fact]
    public async Task BackupCodeConsumedInSudo_ShouldNotBeReplayable_InLoginVerify2FA()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "backup.replay",
            Email = "backup@scripe.test",
            PasswordHash = "pw-hash",
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "SECRET-1",
            BackupCodesJson = "[\"HASH-CODE-1\",\"HASH-CODE-2\"]",
            Tenant = new Tenant { Id = tenantId, IsActive = true },
        };

        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        adminRepo
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(admin);
        adminRepo
            .GetByIdentifierForLoginAsync("backup.replay", tenantId, Arg.Any<CancellationToken>())
            .Returns(admin);

        var passkeyRepo = Substitute.For<IAdminPasskeyRepository>();
        passkeyRepo.GetByAdminIdAsync(adminId, Arg.Any<CancellationToken>()).Returns([]);

        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Verify("Pass!1234", "pw-hash").Returns(true);

        var tfa = Substitute.For<ITfaService>();
        tfa.HashBackupCode("BACKUP-001").Returns("HASH-CODE-1");
        tfa.VerifyCode(Arg.Any<string>(), Arg.Any<string>()).Returns(false);

        var sudo = CreateSudo(adminId, adminRepo, passkeyRepo, null, hasher, tfa);

        // Step 1: Consume BACKUP-001 in Sudo verification.
        var sudoOk = await sudo.VerifyAndIssueAsync(
            adminId,
            new VerifySudoRequest("totp", TotpCode: "BACKUP-001")
        );
        sudoOk.IsSuccess.Should().BeTrue();
        admin.BackupCodesJson.Should().NotContain("HASH-CODE-1");
        admin.BackupCodesJson.Should().Contain("HASH-CODE-2");

        // Step 2: Replaying the SAME consumed backup code in Verify2FACommandHandler MUST fail.
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(c => (string)c[0]);
        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc-t").Returns(tenantId);

        var verify2Fa = new Verify2FACommandHandler(
            adminRepo,
            Substitute.For<IRefreshTokenRepository>(),
            hasher,
            Substitute.For<IJwtService>(),
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAdminSecurityService>(),
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<IAuditService>(),
            Microsoft.Extensions.Options.Options.Create(new SecurityOptions()),
            l,
            Substitute.For<IMapper>(),
            idEnc,
            Substitute.For<ISubscriptionStatusProvider>(),
            Substitute.For<ITwoFactorPendingTicketService>()
        );

        var loginReplay = await verify2Fa.Handle(
            new Verify2FACommand("backup.replay", "Pass!1234", "BACKUP-001", "enc-t"),
            CancellationToken.None
        );
        loginReplay.IsFailure.Should().BeTrue();
        loginReplay.Error.Code.Should().Be(ErrorCodes.TwoFactorInvalidCode);
    }

    private static SudoService CreateSudo(
        Guid adminId,
        IUserRepository adminRepo,
        IAdminPasskeyRepository passkeyRepo,
        ISecurityPolicyService? policySvc,
        IPasswordHasher hasher,
        ITfaService tfa
    )
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.IsAdmin.Returns(true);
        currentUser.IsAuthenticated.Returns(true);
        currentUser.GetClaim("jti").Returns("sid-crossflow-1");

        var accessor = new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(
                    new ClaimsIdentity([new Claim("jti", "sid-crossflow-1")], "Test")
                ),
            },
        };

        return new SudoService(
            new MemoryDistributedCache(
                Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions())
            ),
            adminRepo,
            passkeyRepo,
            Substitute.For<IWebAuthnChallengeRepository>(),
            Substitute.For<ITenantRepository>(),
            hasher,
            tfa,
            Substitute.For<IWebAuthnService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            currentUser,
            Substitute.For<IAuditService>(),
            Microsoft.Extensions.Options.Options.Create(
                new JwtOptions { Secret = "sudo-crossflow-test-signing-key-32!" }
            ),
            NullLogger<SudoService>.Instance,
            accessor,
            securityPolicyService: policySvc
        );
    }

    private static EffectiveSecurityPolicyDto CreatePolicy(Guid? tenantId, bool require2Fa) =>
        new(
            tenantId,
            new PasswordPolicyDto(8, 128, false, false, false, false, null, 0, false),
            new LockoutPolicyDto(MaxAttempts: 5, LockoutMinutes: 15),
            new MfaPolicyDto(require2Fa),
            new SessionPolicyDto(60, 7, 60, null),
            new VerificationPolicyDto(15, 15, 3, 15, 5, 60)
        );
}
