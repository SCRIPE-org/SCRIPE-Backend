using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Admin;
using Identity.Application.Commands.Auth;
using Identity.Application.Commands.CustomerAccount;
using Identity.Application.Commands.Signup;
using Identity.Application.Commands.Tenant;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;
using AdminEntity = Identity.Domain.Entities.Admin;
using CustomerAccountEntity = Identity.Domain.Entities.CustomerAccount;
using TenantEntity = Identity.Domain.Entities.Tenant;

namespace Identity.Application.Tests.Security;

/// <summary>
/// Security regression tests covering invitation-only onboarding (<c>PWD-01</c>),
/// single-admin reset token binding (<c>PWD-02</c>), <c>SsoOnly</c> &amp; audited break-glass
/// policy enforcement (<c>PWD-03</c>), unactivated disclosure removal (<c>PWD-04</c>),
/// constant-time dummy verification (<c>PWD-06</c>), signup cooldown parity (<c>SIGNUP-ORACLE-01</c>),
/// and bootstrap breached-password rejection (<c>CRED-02</c>).
/// </summary>
public sealed class PasswordLifecycleAndSsoPolicyTests
{
    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        l.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());
        l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        return l;
    }

    private static ISecurityPolicyService CreateHybridPolicyService(
        TenantAuthenticationMode authMode = TenantAuthenticationMode.Hybrid,
        bool allowBreakGlass = true
    )
    {
        var svc = Substitute.For<ISecurityPolicyService>();
        svc.GetEffectivePolicyAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(
                new EffectiveSecurityPolicyDto(
                    null,
                    new PasswordPolicyDto(8, 128, false, false, false, false, null, 0, false),
                    new LockoutPolicyDto(5, 15),
                    new MfaPolicyDto(false),
                    new SessionPolicyDto(30, 7, 60, null),
                    new VerificationPolicyDto(30, 10, 3, 15, 5, 60)
                )
            );
        svc.GetEffectiveTenantSettingsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(
                new TenantSettings
                {
                    AuthenticationMode = authMode,
                    AllowOwnerBreakGlassLocalLogin = allowBreakGlass,
                }
            );
        svc.GetPasswordPolicyAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new PasswordPolicyDto(8, 128, false, false, false, false, null, 0, false));
        return svc;
    }

    [Fact]
    public void LegacyManualSetupCommand_ShouldBeCompletelyRemovedFromIdentityAssembly()
    {
        var identityAsm = typeof(CreateAdminCommand).Assembly;
        identityAsm
            .GetTypes()
            .Should()
            .NotContain(t => t.Name.Contains("ManualSetup", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task AdminResetWithOtp_ShouldBindStrictlyToTargetAdminId_EvenWhenSameEmailSharesTenantOrAnotherAdmin()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var targetAdminId = Guid.NewGuid();
        var otherAdminId = Guid.NewGuid();
        var l = CreateLocalizer();

        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(tenantA).Returns("enc-a");
        enc.Encrypt(tenantB).Returns("enc-b");
        enc.TryDecrypt("enc-b").Returns(tenantB);

        var adminRepo = Substitute.For<IAdminRepository>();
        var targetAdmin = new AdminEntity
        {
            Id = targetAdminId,
            TenantId = tenantA,
            Username = "alice-a",
            Email = "alice@example.test",
            IsActive = true,
            IsAccountActivated = true,
            Tenant = new TenantEntity
            {
                Id = tenantA,
                Code = "A",
                Name = "Club A",
                IsActive = true,
            },
        };
        var siblingAdmin = new AdminEntity
        {
            Id = otherAdminId,
            TenantId = tenantB,
            Username = "alice-b",
            Email = "alice@example.test",
            IsActive = true,
            IsAccountActivated = true,
            Tenant = new TenantEntity
            {
                Id = tenantB,
                Code = "B",
                Name = "Club B",
                IsActive = true,
            },
        };
        adminRepo
            .FindByEmailAcrossTenantsAsync("alice@example.test", Arg.Any<CancellationToken>())
            .Returns([targetAdmin, siblingAdmin]);
        adminRepo
            .GetAllByEmailForPasswordResetAsync("alice@example.test", Arg.Any<CancellationToken>())
            .Returns([targetAdmin, siblingAdmin]);

        var rawToken = "secret-admin-reset-token-123";
        var tokenHash = PasswordRecoveryHelpers.ComputeLowerSha256Hex(rawToken);
        var tokenEntity = new PasswordResetToken
        {
            Id = Guid.NewGuid(),
            NormalizedEmail = "alice@example.test",
            TokenHash = tokenHash,
            Purpose = PasswordResetToken.PurposeMagicLink,
            ScopedTenantId = tenantA,
            TargetAdminId = targetAdminId,
            AllowedTenantIdsJson = "[\"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa\"]",
            ExpiresAt = DateTime.UtcNow.AddMinutes(30),
        };
        // Include tenantA + tenantB in AllowedTenantIdsJson to prove TargetAdminId alone still binds tightly
        tokenEntity.AllowedTenantIdsJson = System.Text.Json.JsonSerializer.Serialize(
            new[] { tenantA.ToString("D"), tenantB.ToString("D") }
        );

        var resetTokenRepo = Substitute.For<IPasswordResetTokenRepository>();
        resetTokenRepo
            .FindByEmailAndTokenHashAsync(
                "alice@example.test",
                tokenHash,
                PasswordResetToken.PurposeMagicLink,
                Arg.Any<CancellationToken>()
            )
            .Returns(tokenEntity);
        resetTokenRepo
            .FindByEmailAndTokenHashAsync(
                "alice@example.test",
                PasswordRecoveryHelpers.ComputeLowerSha256Hex("grant-tok"),
                PasswordResetToken.PurposeResetGrant,
                Arg.Any<CancellationToken>()
            )
            .Returns((PasswordResetToken?)null);

        var uow = Substitute.For<IIdentityUnitOfWork>();
        var verifyHandler = new AdminVerifyResetOtpCommandHandler(
            Substitute.For<IOtpService>(),
            adminRepo,
            resetTokenRepo,
            CreateHybridPolicyService(),
            enc,
            uow,
            l
        );

        var verifyResult = await verifyHandler.Handle(
            new AdminVerifyResetOtpCommand("alice@example.test", rawToken, "magic_link"),
            CancellationToken.None
        );

        verifyResult.IsSuccess.Should().BeTrue();
        verifyResult.Value.Workspaces.Should().ContainSingle();
        verifyResult.Value.Workspaces[0].TenantId.Should().Be("enc-a");

        var completeHandler = new AdminResetPasswordWithOtpCommandHandler(
            Substitute.For<IOtpService>(),
            adminRepo,
            resetTokenRepo,
            Substitute.For<IPasswordMutationService>(),
            uow,
            enc,
            l,
            CreateHybridPolicyService()
        );

        var hijackResult = await completeHandler.Handle(
            new AdminResetPasswordWithOtpCommand(
                "alice@example.test",
                rawToken,
                "NewStr0ng!Pass12",
                TenantIds: ["enc-b"],
                Method: "magic_link"
            ),
            CancellationToken.None
        );
        hijackResult.IsFailure.Should().BeTrue();
        hijackResult.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task UpdateTenantSettings_ShouldRequireActiveSsoProviderBeforeEnablingSsoOnly()
    {
        var tenantId = Guid.NewGuid();
        var l = CreateLocalizer();
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-tenant").Returns(tenantId);

        var tenant = new TenantEntity
        {
            Id = tenantId,
            Code = "ACME",
            Name = "Acme Club",
            IsActive = true,
            Settings = new TenantSettings
            {
                TenantId = tenantId,
                AllowOwnerBreakGlassLocalLogin = false,
            },
        };
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);

        var scope = Substitute.For<IDataScopeService>();
        scope
            .GetAccessibleTenantIdsAsync("tenants.update", Arg.Any<CancellationToken>())
            .Returns([tenantId]);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(Guid.NewGuid());
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.HasPermission("tenants.update").Returns(true);
        currentUser.HasPermission("tenant_security_policy.update").Returns(true);
        currentUser.CanAccessTenant(tenantId).Returns(true);

        var idpRepo = Substitute.For<IIdentityProviderRepository>();
        idpRepo
            .GetEnabledForAdminsAsync(tenantId, "inherit", Arg.Any<CancellationToken>())
            .Returns([]);
        idpRepo
            .GetEnabledForCustomerAccountsAsync(tenantId, "inherit", Arg.Any<CancellationToken>())
            .Returns([]);

        // General tenant settings endpoint must refuse security policy mutations (F-SEC-001)
        var legacyHandler = new UpdateTenantSettingsCommandHandler(
            tenantRepo,
            enc,
            scope,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IPublisher>(),
            currentUser,
            l,
            identityProviderRepository: idpRepo
        );
        var refused = await legacyHandler.Handle(
            new UpdateTenantSettingsCommand(
                "enc-tenant",
                AuthenticationMode: TenantAuthenticationMode.SsoOnly
            ),
            CancellationToken.None
        );
        refused.IsFailure.Should().BeTrue();
        refused.Error.Code.Should().Be("Identity.SecurityPolicyMutationForbidden");

        var securityScope = Substitute.For<IDataScopeService>();
        securityScope
            .GetAccessibleTenantIdsAsync(
                "tenant_security_policy.update",
                Arg.Any<CancellationToken>()
            )
            .Returns([tenantId]);

        var handler = new UpdateTenantSecurityPolicyCommandHandler(
            tenantRepo,
            securityScope,
            Substitute.For<IIdentityUnitOfWork>(),
            currentUser,
            l,
            identityProviderRepository: idpRepo
        );

        var blocked = await handler.Handle(
            new UpdateTenantSecurityPolicyCommand(
                tenantId,
                AuthenticationMode: TenantAuthenticationMode.SsoOnly,
                RowVersion: tenant.Settings!.RowVersion
            ),
            CancellationToken.None
        );
        blocked.IsFailure.Should().BeTrue();
        blocked.Error.Code.Should().Be(ErrorCodes.ValidationFailed);

        idpRepo
            .GetEnabledForAdminsAsync(tenantId, "inherit", Arg.Any<CancellationToken>())
            .Returns([
                new IdentityProvider
                {
                    Name = "Okta",
                    Slug = "okta",
                    EnabledForAdmins = true,
                },
            ]);

        var allowed = await handler.Handle(
            new UpdateTenantSecurityPolicyCommand(
                tenantId,
                AuthenticationMode: TenantAuthenticationMode.SsoOnly,
                AllowOwnerBreakGlassLocalLogin: true,
                RowVersion: tenant.Settings!.RowVersion
            ),
            CancellationToken.None
        );
        allowed.IsSuccess.Should().BeTrue();
        tenant.Settings!.AuthenticationMode.Should().Be(TenantAuthenticationMode.SsoOnly);
        tenant.Settings!.AllowOwnerBreakGlassLocalLogin.Should().BeTrue();
    }

    [Fact]
    public async Task AdminLogin_ShouldRejectUnactivatedWithoutDisclosure_RunDummyVerify_AndEnforceSsoOnlyWithBreakGlass()
    {
        var tenantId = Guid.NewGuid();
        var l = CreateLocalizer();
        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Verify(Arg.Any<string>(), Arg.Any<string>()).Returns(false);

        var setupService = Substitute.For<IAccountSetupService>();
        var audit = Substitute.For<IAuditService>();
        var adminRepo = Substitute.For<IAdminRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var sessionIssuer = Substitute.For<ISessionIssuerService>();
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-tenant").Returns(tenantId);

        var unactivatedAdmin = new AdminEntity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = "pending_admin",
            Email = "pending@acme.test",
            PasswordHash = null,
            IsActive = true,
            IsAccountActivated = false,
            Tenant = new TenantEntity
            {
                Id = tenantId,
                Code = "ACME",
                Name = "Acme",
                IsActive = true,
                Settings = new TenantSettings
                {
                    TenantId = tenantId,
                    AuthenticationMode = TenantAuthenticationMode.Hybrid,
                },
            },
        };
        adminRepo
            .GetByIdentifierForLoginAsync("pending_admin", tenantId, Arg.Any<CancellationToken>())
            .Returns(unactivatedAdmin);

        var handler = new AdminLoginCommandHandler(
            adminRepo,
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IJwtService>(),
            hasher,
            uow,
            Substitute.For<IAdminSecurityService>(),
            Substitute.For<IAdminPermissionCache>(),
            enc,
            Microsoft.Extensions.Options.Options.Create(new SecurityOptions()),
            audit,
            Substitute.For<ISubscriptionStatusProvider>(),
            Substitute.For<ITenantPasswordValidator>(),
            Substitute.For<IWorkspaceRepository>(),
            Substitute.For<IMenuItemRepository>(),
            Substitute.For<IRoleMenuItemRepository>(),
            l,
            Substitute.For<IMapper>(),
            NullLogger<AdminLoginCommandHandler>.Instance,
            Substitute.For<IEmailSender>(),
            setupService,
            sessionIssuerService: sessionIssuer,
            securityPolicyService: CreateHybridPolicyService()
        );

        var unactivatedRes = await handler.Handle(
            new AdminLoginCommand(
                "pending_admin",
                "Wrong#Pass123",
                "enc-tenant",
                null,
                "127.0.0.1"
            ),
            CancellationToken.None
        );

        unactivatedRes.IsFailure.Should().BeTrue();
        unactivatedRes.Error.Code.Should().Be(ErrorCodes.InvalidCredentials);
        await setupService.DidNotReceiveWithAnyArgs().ResendSetupEmailAsync(default!, default);
        hasher
            .Received()
            .Verify("Wrong#Pass123", ConstantTimePasswordVerificationHelper.DummyPasswordHash);

        // SsoOnly checks (non-owner vs owner break-glass)
        var ssoTenant = new TenantEntity
        {
            Id = tenantId,
            Code = "ACME",
            Name = "Acme",
            IsActive = true,
            Settings = new TenantSettings
            {
                TenantId = tenantId,
                AuthenticationMode = TenantAuthenticationMode.SsoOnly,
                AllowOwnerBreakGlassLocalLogin = true,
            },
        };
        var staffAdmin = new AdminEntity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = "staff",
            Email = "staff@acme.test",
            PasswordHash = "staff-hash",
            IsActive = true,
            IsAccountActivated = true,
            IsProtected = false,
            IsSuperAdmin = false,
            IsLastSuperAdminInTenant = false,
            Tenant = ssoTenant,
        };
        adminRepo
            .GetByIdentifierForLoginAsync("staff", tenantId, Arg.Any<CancellationToken>())
            .Returns(staffAdmin);

        var staffBreakGlassRes = await handler.Handle(
            new AdminLoginCommand(
                "staff",
                "Right#Pass123",
                "enc-tenant",
                null,
                "127.0.0.1",
                BreakGlass: true
            ),
            CancellationToken.None
        );
        staffBreakGlassRes.IsFailure.Should().BeTrue();
        staffBreakGlassRes.Error.Code.Should().Be(TenantSsoPolicyHelper.SsoRequiredErrorCode);
        await audit
            .Received(1)
            .LogSecurityEventAsync(
                AuditEventTypes.BreakGlassLocalLoginDenied,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );

        var ownerAdmin = new AdminEntity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = "owner",
            Email = "owner@acme.test",
            PasswordHash = "owner-hash",
            IsActive = true,
            IsAccountActivated = true,
            IsProtected = true,
            Tenant = ssoTenant,
        };
        adminRepo
            .GetByIdentifierForLoginAsync("owner", tenantId, Arg.Any<CancellationToken>())
            .Returns(ownerAdmin);
        hasher.Verify("Owner#Pass123", "owner-hash").Returns(true);
        var expectedTokens = new TokenResponse("jwt", "rt", DateTime.UtcNow.AddMinutes(30));
        sessionIssuer
            .IssueAdminSessionAsync(
                Arg.Any<AdminSessionIssueRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success(new SessionIssueResult(expectedTokens, null, null, false)));

        var ownerNormalRes = await handler.Handle(
            new AdminLoginCommand(
                "owner",
                "Owner#Pass123",
                "enc-tenant",
                null,
                "127.0.0.1",
                BreakGlass: false
            ),
            CancellationToken.None
        );
        ownerNormalRes.IsFailure.Should().BeTrue();
        ownerNormalRes.Error.Code.Should().Be(TenantSsoPolicyHelper.SsoRequiredErrorCode);

        var ownerBreakGlassRes = await handler.Handle(
            new AdminLoginCommand(
                "owner",
                "Owner#Pass123",
                "enc-tenant",
                null,
                "127.0.0.1",
                BreakGlass: true
            ),
            CancellationToken.None
        );
        ownerBreakGlassRes.IsSuccess.Should().BeTrue();
        await audit
            .Received(1)
            .LogSecurityEventAsync(
                AuditEventTypes.BreakGlassLocalLoginUsed,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task UserLoginAndPasswordChanges_ShouldEnforceSsoOnly_AndRunDummyVerifyOnUnknownUser()
    {
        var tenantId = Guid.NewGuid();
        var l = CreateLocalizer();
        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Verify(Arg.Any<string>(), Arg.Any<string>()).Returns(false);

        var userRepo = Substitute.For<ICustomerAccountRepository>();
        userRepo
            .GetByUsernameOrEmailAsync("ghost", Arg.Any<CancellationToken>())
            .Returns((CustomerAccountEntity?)null);

        var userLoginHandler = new CustomerAccountLoginCommandHandler(
            userRepo,
            Substitute.For<IRefreshTokenRepository>(),
            hasher,
            Substitute.For<IJwtService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Microsoft.Extensions.Options.Options.Create(new SecurityOptions()),
            l,
            securityPolicyService: CreateHybridPolicyService(
                TenantAuthenticationMode.SsoOnly,
                allowBreakGlass: false
            )
        );

        var ghostRes = await userLoginHandler.Handle(
            new CustomerAccountLoginCommand("ghost", "AnyPass#1", null, "127.0.0.1"),
            CancellationToken.None
        );
        ghostRes.IsFailure.Should().BeTrue();
        ghostRes.Error.Code.Should().Be(ErrorCodes.InvalidCredentials);
        hasher
            .Received(1)
            .Verify("AnyPass#1", ConstantTimePasswordVerificationHelper.DummyPasswordHash);

        var ssoUser = new CustomerAccountEntity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = "member1",
            Email = "member1@acme.test",
            PasswordHash = "u-hash",
            IsActive = true,
            IsAccountActivated = true,
            MustChangePassword = true,
            Tenant = new TenantEntity
            {
                Id = tenantId,
                Code = "ACME",
                Name = "Acme",
                IsActive = true,
                Settings = new TenantSettings
                {
                    TenantId = tenantId,
                    AuthenticationMode = TenantAuthenticationMode.SsoOnly,
                },
            },
        };
        userRepo
            .GetByUsernameOrEmailAsync("member1", Arg.Any<CancellationToken>())
            .Returns(ssoUser);
        var ssoLoginRes = await userLoginHandler.Handle(
            new CustomerAccountLoginCommand("member1", "AnyPass#1", null, "127.0.0.1"),
            CancellationToken.None
        );
        ssoLoginRes.IsFailure.Should().BeTrue();
        ssoLoginRes.Error.Code.Should().Be(TenantSsoPolicyHelper.SsoRequiredErrorCode);

        // User forced password change must also refuse when SsoOnly is active.
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(ssoUser.Id);
        currentUser.IsImpersonating.Returns(false);
        userRepo
            .GetByIdTrackedWithTenantAsync(ssoUser.Id, Arg.Any<CancellationToken>())
            .Returns(ssoUser);

        var forceUserChange = new ForceCustomerAccountChangePasswordCommandHandler(
            currentUser,
            userRepo,
            hasher,
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IPasswordMutationService>(),
            Substitute.For<ISessionIssuerService>(),
            l
        );
        var forceRes = await forceUserChange.Handle(
            new ForceCustomerAccountChangePasswordCommand(
                "NewPass!1234",
                "NewPass!1234",
                null,
                null,
                null
            ),
            CancellationToken.None
        );
        forceRes.IsFailure.Should().BeTrue();
        forceRes.Error.Code.Should().Be(TenantSsoPolicyHelper.SsoRequiredErrorCode);
    }

    [Fact]
    public async Task SendSignupOtp_ShouldReturnUniformResponseEvenDuringActiveCooldown()
    {
        var otp = Substitute.For<IOtpService>();
        otp.CanSendOtpAsync(
                "user@example.test",
                OtpPurpose.SignupEmailVerification,
                Arg.Any<CancellationToken>()
            )
            .Returns(new OtpSendCheckResult(false, "Cooldown", 45, 0));

        var handler = new SendSignupOtpCommandHandler(
            otp,
            Substitute.For<IEmailSender>(),
            NullLogger<SendSignupOtpCommandHandler>.Instance
        );

        var result = await handler.Handle(
            new SendSignupOtpCommand("user@example.test"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Sent.Should().BeTrue();
        result.Value.Message.Should().BeNull();
        result.Value.RetryAfterSeconds.Should().BeNull();
    }

    [Fact]
    public void BootstrapCredentialPolicy_ShouldRejectBreachedPasswordInNonDevelopment()
    {
        Action act = () =>
            BootstrapCredentialPolicy.ValidateBootstrapPasswordComplexity(
                "Password1234!",
                "system super admin"
            );
        act.Should().Throw<InvalidOperationException>().WithMessage("*breached*");
    }
}
