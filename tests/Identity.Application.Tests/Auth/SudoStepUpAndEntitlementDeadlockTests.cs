using System.Security.Claims;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.User;
using Identity.Application.Commands.Auth;
using Identity.Application.Commands.Tenant;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Identity.Infrastructure.Settings;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Regression tests verifying entitlement/policy consistency (<c>SESS-02</c>, <c>SESS-03</c>),
/// Sudo step-up factor-upgrade re-validation (<c>SUDO-01</c>), <c>MFA-06</c> passwordless SSO flows,
/// and <c>SESS-05</c> Sudo revocation on 2FA disablement.
/// </summary>
public sealed class SudoStepUpAndEntitlementDeadlockTests
{
    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        l[Arg.Any<string>(), Arg.Any<object[]>()].Returns(ci => ci.Arg<string>());
        return l;
    }

    private static EffectiveSecurityPolicyDto CreatePolicy(Guid? tenantId, bool require2Fa) =>
        new(
            tenantId,
            new PasswordPolicyDto(8, 128, false, false, false, false, null, 0, false),
            new LockoutPolicyDto(5, 15),
            new MfaPolicyDto(Require2FA: require2Fa),
            new SessionPolicyDto(30, 7, 60, null),
            new VerificationPolicyDto(10, 10, 3, 15, 5, 60)
        );

    [Fact]
    public async Task TenantSettingsUpdate_ShouldRejectRequire2FA_WhenIdentity2FaFeatureDisabled()
    {
        var tenantId = Guid.NewGuid();
        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Starter",
            Code = "starter",
            Settings = new TenantSettings { TenantId = tenantId, Require2FA = false },
        };
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        var features = Substitute.For<IFeatureChecker>();
        features
            .IsEnabledAsync(tenantId, "Identity.2FA.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);

        var currentHandler = new UpdateCurrentTenantSettingsCommandHandler(
            tenantRepo,
            Substitute.For<ICustomizationRepository>(),
            currentUser,
            uow,
            CreateLocalizer(),
            features
        );
        var blockedBrandingCurrent = await currentHandler.Handle(
            new UpdateCurrentTenantSettingsCommand(Require2FA: true),
            CancellationToken.None
        );
        blockedBrandingCurrent.IsFailure.Should().BeTrue();
        blockedBrandingCurrent.Error.Type.Should().Be(ErrorType.Forbidden);
        blockedBrandingCurrent.Error.Code.Should().Be("Identity.SecurityPolicyMutationForbidden");

        var currentSecurityUser = Substitute.For<ICurrentUser>();
        currentSecurityUser.EffectiveTenantId.Returns(tenantId);
        currentSecurityUser.TenantId.Returns(tenantId);
        currentSecurityUser.HasPermission("tenant_security_policy.update").Returns(true);
        currentSecurityUser.CanAccessTenant(tenantId).Returns(true);
        var currentSecurityHandler = new UpdateCurrentTenantSecurityPolicyCommandHandler(
            tenantRepo,
            currentSecurityUser,
            uow,
            CreateLocalizer(),
            features
        );
        var currentRes = await currentSecurityHandler.Handle(
            new UpdateCurrentTenantSecurityPolicyCommand(
                Require2FA: true,
                RowVersion: tenant.Settings.RowVersion
            ),
            CancellationToken.None
        );
        currentRes.IsFailure.Should().BeTrue();
        currentRes.Error.Type.Should().Be(ErrorType.Validation);
        currentRes.Error.Code.Should().Be(ErrorCodes.FeatureDisabled);

        var drillCurrent = Substitute.For<ICurrentUser>();
        drillCurrent.HasPermission("tenants.update").Returns(true);
        drillCurrent.HasPermission("tenant_security_policy.update").Returns(true);
        drillCurrent.EffectiveTenantId.Returns(tenantId);
        drillCurrent.CanAccessTenant(tenantId).Returns(true);
        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc-t").Returns(tenantId);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("tenants.update", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);
        dataScope
            .GetAccessibleTenantIdsAsync(
                "tenant_security_policy.update",
                Arg.Any<CancellationToken>()
            )
            .Returns((IReadOnlyList<Guid>?)null);

        var blockedDrill = await new UpdateTenantSettingsCommandHandler(
            tenantRepo,
            idEnc,
            dataScope,
            uow,
            Substitute.For<IPublisher>(),
            drillCurrent,
            CreateLocalizer(),
            features
        ).Handle(
            new UpdateTenantSettingsCommand("enc-t", Require2FA: true),
            CancellationToken.None
        );
        blockedDrill.IsFailure.Should().BeTrue();
        blockedDrill.Error.Type.Should().Be(ErrorType.Forbidden);
        blockedDrill.Error.Code.Should().Be("Identity.SecurityPolicyMutationForbidden");

        var drillSecurityHandler = new UpdateTenantSecurityPolicyCommandHandler(
            tenantRepo,
            dataScope,
            uow,
            drillCurrent,
            CreateLocalizer(),
            features
        );
        var drillRes = await drillSecurityHandler.Handle(
            new UpdateTenantSecurityPolicyCommand(
                tenantId,
                Require2FA: true,
                RowVersion: tenant.Settings.RowVersion
            ),
            CancellationToken.None
        );
        drillRes.IsFailure.Should().BeTrue();
        drillRes.Error.Type.Should().Be(ErrorType.Validation);
        drillRes.Error.Code.Should().Be(ErrorCodes.FeatureDisabled);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SecurityPolicyService_ShouldFailSafeRequire2FaToFalse_AndLogWarning_WhenFeatureDisabled()
    {
        var tenantId = Guid.NewGuid();
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = tenantId,
                    Code = "legacy",
                    Name = "Legacy",
                    Settings = new TenantSettings { TenantId = tenantId, Require2FA = true },
                }
            );
        var features = Substitute.For<IFeatureChecker>();
        features
            .IsEnabledAsync(tenantId, "Identity.2FA.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);
        var logger = Substitute.For<ILogger<SecurityPolicyService>>();

        var svc = new SecurityPolicyService(
            tenantRepo,
            features,
            Microsoft.Extensions.Options.Options.Create(new SecurityOptions()),
            Microsoft.Extensions.Options.Options.Create(new JwtOptions()),
            Microsoft.Extensions.Options.Options.Create(new VerificationSettings()),
            logger
        );
        var policy = await svc.GetEffectivePolicyAsync(tenantId, CancellationToken.None);

        policy.Mfa.Require2FA.Should().BeFalse();
        logger
            .ReceivedWithAnyArgs()
            .Log(
                LogLevel.Warning,
                Arg.Any<EventId>(),
                Arg.Any<object>(),
                Arg.Any<Exception?>(),
                Arg.Any<Func<object, Exception?, string>>()
            );
    }

    [Fact]
    public async Task Enable2FACommand_ShouldNotRequireFeatureBehavior_AndAllowPlatformSuperAdmin()
    {
        typeof(Enable2FACommand).IsAssignableTo(typeof(IRequireFeature)).Should().BeFalse();
        var adminId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "platform.ops",
            Email = "platform.ops@scripe.test",
            TenantId = null,
            IsSuperAdmin = false,
            IsActive = true,
        };
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        var tfa = Substitute.For<ITfaService>();
        tfa.GenerateSetupInfo(admin.Username, Arg.Any<string>())
            .Returns(new TfaSetupResult("SECRET", "qr-uri", "SECRET"));
        tfa.GenerateBackupCodes(10).Returns(["C1", "C2"]);
        tfa.HashBackupCode(Arg.Any<string>()).Returns("HASH");
        var features = Substitute.For<IFeatureChecker>();

        var handler = new Enable2FACommandHandler(
            adminRepo,
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            CreateLocalizer(),
            features
        );
        (await handler.Handle(new Enable2FACommand(adminId), CancellationToken.None))
            .IsSuccess.Should()
            .BeTrue();
        await features.DidNotReceiveWithAnyArgs().IsEnabledAsync(default, default!, default);
    }

    [Fact]
    public async Task SudoValidation_ShouldRefuseDowngradedPasswordTicket_AfterPasskeyOrRequire2FaUpgrade()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "sudo.upgrade",
            PasswordHash = "pw-hash",
            IsActive = true,
        };
        var passkeys = new List<UserPasskey>();
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        var passkeyRepo = Substitute.For<IAdminPasskeyRepository>();
        passkeyRepo.GetByAdminIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(_ => passkeys);
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(tenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = tenantId,
                    Code = "t",
                    Name = "T",
                    Settings = new TenantSettings { TenantId = tenantId, Require2FA = false },
                }
            );
        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Verify("Pass!123", "pw-hash").Returns(true);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.IsAuthenticated.Returns(true);
        currentUser.IsAdmin.Returns(true);
        currentUser.GetClaim("jti").Returns("sid-upgrade-1");

        var sudo = new SudoService(
            new MemoryDistributedCache(
                Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions())
            ),
            adminRepo,
            passkeyRepo,
            Substitute.For<IWebAuthnChallengeRepository>(),
            tenantRepo,
            hasher,
            Substitute.For<ITfaService>(),
            Substitute.For<IWebAuthnService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            currentUser,
            Substitute.For<IAuditService>(),
            Microsoft.Extensions.Options.Options.Create(
                new JwtOptions { Secret = "sudo-unit-test-signing-key-32-chars!" }
            ),
            NullLogger<SudoService>.Instance,
            new HttpContextAccessor
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity([new Claim("jti", "sid-upgrade-1")], "Test")
                    ),
                },
            }
        );

        var pwTicket = await sudo.VerifyAndIssueAsync(
            adminId,
            new VerifySudoRequest("password", Password: "Pass!123")
        );
        pwTicket.IsSuccess.Should().BeTrue();
        passkeys.Add(
            new UserPasskey
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                CredentialId = "c1",
                PublicKey = "p1",
            }
        );

        var afterPasskey = await sudo.ValidateCurrentSessionElevationAsync(
            adminId,
            pwTicket.Value.SudoToken
        );
        afterPasskey.IsValid.Should().BeFalse();
        afterPasskey.FailureCode.Should().Be("Identity.SudoPolicyDowngradeRefused");

        var afterEviction = await sudo.ValidateCurrentSessionElevationAsync(
            adminId,
            pwTicket.Value.SudoToken
        );
        afterEviction.IsValid.Should().BeFalse();
        afterEviction.FailureCode.Should().Be("Identity.SudoRevokedOrExpired");
    }

    [Fact]
    public async Task PasswordlessSsoAccounts_ShouldAllowOptionalDisable2FA_WithStrongFactor_AndHonorRequire2FA()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "sso.adm",
            PasswordHash = "",
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "SEC",
        };
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        adminRepo
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(admin);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        var policySvc = Substitute.For<ISecurityPolicyService>();
        policySvc
            .GetEffectivePolicyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(CreatePolicy(tenantId, require2Fa: true));
        var passkeyRepo = Substitute.For<IAdminPasskeyRepository>();
        passkeyRepo.GetByAdminIdAsync(adminId, Arg.Any<CancellationToken>()).Returns([]);
        var tfa = Substitute.For<ITfaService>();
        tfa.VerifyCode("SEC", "123456").Returns(true);
        tfa.HashCode("123456").Returns("H-1");
        var sudoSvc = Substitute.For<ISudoService>();

        var adminHandler = new Disable2FACommandHandler(
            adminRepo,
            Substitute.For<IPasswordHasher>(),
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            CreateLocalizer(),
            null,
            null,
            currentUser,
            policySvc,
            passkeyRepo,
            sudoService: sudoSvc
        );
        (
            await adminHandler.Handle(
                new Disable2FACommand(adminId, null, "123456"),
                CancellationToken.None
            )
        )
            .Error.Code.Should()
            .Be(ErrorCodes.MfaEnrollmentRequired);

        policySvc
            .GetEffectivePolicyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(CreatePolicy(tenantId, require2Fa: false));
        (
            await adminHandler.Handle(
                new Disable2FACommand(adminId, null, "123456"),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();
        await sudoSvc.Received(1).LockAsync(adminId, Arg.Any<CancellationToken>());

        // Passwordless admin with enrolled passkey + Passkey Sudo can also disable without typing TOTP again
        admin.IsTwoFactorEnabled = true;
        admin.TwoFactorSecret = "SEC";
        passkeyRepo
            .GetByAdminIdAsync(adminId, Arg.Any<CancellationToken>())
            .Returns([
                new UserPasskey
                {
                    Id = Guid.NewGuid(),
                    AdminId = adminId,
                    IsDeleted = false,
                },
            ]);
        sudoSvc
            .ValidateCurrentSessionElevationAsync(adminId, null, Arg.Any<CancellationToken>())
            .Returns(
                new SudoValidationOutcome(
                    true,
                    null,
                    null,
                    "passkey",
                    DateTime.UtcNow.AddMinutes(5)
                )
            );
        (
            await adminHandler.Handle(
                new Disable2FACommand(adminId, null, null),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();

        // Passwordless SSO end-user
        var userId = Guid.NewGuid();
        var user = new CustomerAccount
        {
            Id = userId,
            TenantId = tenantId,
            Username = "sso.usr",
            PasswordHash = null,
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "USEC",
        };
        var userRepo = Substitute.For<ICustomerAccountRepository>();
        userRepo.GetByIdTrackedWithTenantAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        currentUser.Id.Returns(userId);
        tfa.VerifyCode("USEC", "654321").Returns(true);
        tfa.HashCode("654321").Returns("UH-1");
        var userHandler = new DisableCustomerAccount2FACommandHandler(
            userRepo,
            Substitute.For<IPasswordHasher>(),
            Substitute.For<IIdentityUnitOfWork>(),
            currentUser,
            Substitute.For<IDataScopeService>(),
            CreateLocalizer(),
            null,
            tfa,
            securityPolicyService: policySvc
        );
        (
            await userHandler.Handle(
                new DisableCustomerAccount2FACommand(userId, null, "654321"),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();
    }

    [Fact]
    public async Task PasswordlessSsoAdmin_ShouldSetupInitialLocalPassword_AndRespectPasskeySudo()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "sso.init",
            Email = "sso@t.test",
            PasswordHash = "",
            IsActive = true,
            IsAccountActivated = true,
        };
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc-sso").Returns(adminId);
        var current = Substitute.For<ICurrentUser>();
        current.Id.Returns(adminId);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("admins.update", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);
        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Hash("InitialPass!9").Returns("hashed-init");
        var passkeyRepo = Substitute.For<IAdminPasskeyRepository>();
        var sudoSvc = Substitute.For<ISudoService>();

        var handler = new ChangeUserPasswordCommandHandler(
            adminRepo,
            idEnc,
            hasher,
            Substitute.For<ITfaService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            dataScope,
            Substitute.For<IAuditService>(),
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IAccountRevocationCache>(),
            Substitute.For<IAuditHubSubscriptionRegistry>(),
            Substitute.For<IEmailSender>(),
            NullLogger<ChangeUserPasswordCommandHandler>.Instance,
            CreateLocalizer(),
            current,
            sudoService: sudoSvc,
            passkeyRepository: passkeyRepo
        );

        // With Passkey present and missing Sudo -> fail closed with Identity.SudoRequired
        passkeyRepo
            .GetByAdminIdAsync(adminId, Arg.Any<CancellationToken>())
            .Returns([
                new UserPasskey
                {
                    Id = Guid.NewGuid(),
                    AdminId = adminId,
                    IsDeleted = false,
                },
            ]);
        sudoSvc
            .ValidateCurrentSessionElevationAsync(adminId, null, Arg.Any<CancellationToken>())
            .Returns(
                new SudoValidationOutcome(
                    false,
                    "Identity.SudoRequired",
                    "Sudo required",
                    null,
                    null
                )
            );
        var denied = await handler.Handle(
            new ChangeUserPasswordCommand("enc-sso", null, "InitialPass!9"),
            CancellationToken.None
        );
        denied.IsFailure.Should().BeTrue();
        denied.Error.Code.Should().Be("Identity.SudoRequired");

        // With valid Passkey Sudo -> initial password setup succeeds
        sudoSvc
            .ValidateCurrentSessionElevationAsync(adminId, null, Arg.Any<CancellationToken>())
            .Returns(
                new SudoValidationOutcome(
                    true,
                    null,
                    null,
                    "passkey",
                    DateTime.UtcNow.AddMinutes(5)
                )
            );
        var ok = await handler.Handle(
            new ChangeUserPasswordCommand("enc-sso", null, "InitialPass!9"),
            CancellationToken.None
        );
        ok.IsSuccess.Should().BeTrue();
        admin.PasswordHash.Should().Be("hashed-init");
    }
}
