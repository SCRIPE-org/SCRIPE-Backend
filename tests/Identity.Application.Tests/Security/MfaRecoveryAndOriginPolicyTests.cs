using System.Text.Json;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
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
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.BackgroundJobs;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;
using AdminEntity = Identity.Domain.Entities.Admin;
using CustomerAccountEntity = Identity.Domain.Entities.CustomerAccount;
using TenantEntity = Identity.Domain.Entities.Tenant;

namespace Identity.Application.Tests.Security;

/// <summary>
/// Security regression tests covering formal delegated MFA recovery reset &amp; unlock hardening
/// (<c>PWD-07</c>), admin/refresh origin isolation (<c>ADMIN-CROSS-ORIGIN-01</c>, <c>ADMIN-ORIGIN-02</c>),
/// WebAuthn verified per-tenant custom-domain &amp; RP ID binding (<c>WEBAUTHN-CUSTOM-01</c>),
/// and periodic DNS TXT/CNAME ownership revalidation (<c>TENANT-DNS-TTL-01</c>).
/// </summary>
public sealed class MfaRecoveryAndOriginPolicyTests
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

    [Fact]
    public async Task ResetAdminMfa_ShouldBlockProtectedAndHigherPrivilegeTargets_AndForceReEnrollmentOnReset()
    {
        var tenantId = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var l = CreateLocalizer();

        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-target").Returns(targetId);

        var scope = Substitute.For<IDataScopeService>();
        scope
            .GetAccessibleTenantIdsAsync("admins.update", Arg.Any<CancellationToken>())
            .Returns([tenantId]);

        var adminRepo = Substitute.For<IAdminRepository>();
        var passkeyRepo = Substitute.For<IAdminPasskeyRepository>();
        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var revCache = Substitute.For<IAccountRevocationCache>();
        var hubSubs = Substitute.For<IAuditHubSubscriptionRegistry>();
        var sudo = Substitute.For<ISudoService>();
        var audit = Substitute.For<IAuditService>();
        var emailSender = Substitute.For<IEmailSender>();
        emailSender.ForRole(Arg.Any<EmailSenderRole>()).Returns(emailSender);
        var secSvc = Substitute.For<IAdminSecurityService>();

        var caller = Substitute.For<ICurrentUser>();
        caller.Id.Returns(callerId);
        caller.IsImpersonating.Returns(false);
        caller.IsSystemProtectedAdmin.Returns(false);
        caller.IsSuperAdmin.Returns(false);
        caller.TenantId.Returns(tenantId);
        caller.TenantHierarchyPath.Returns("/1/2/");
        caller.Permissions.Returns(["admins.update"]);
        caller.HasPermission("admins.update").Returns(true);
        caller.HasPermissionForTenant("admins.update", tenantId).Returns(true);

        var handler = new ResetAdminMfaCommandHandler(
            adminRepo,
            enc,
            scope,
            secSvc,
            refreshRepo,
            revCache,
            hubSubs,
            Substitute.For<IIdentityUnitOfWork>(),
            audit,
            emailSender,
            caller,
            l,
            NullLogger<ResetAdminMfaCommandHandler>.Instance,
            passkeyRepo,
            sudo
        );

        // 1. IsProtected blocked
        var protectedTarget = new AdminEntity
        {
            Id = targetId,
            TenantId = tenantId,
            Username = "owner",
            Email = "owner@acme.test",
            IsProtected = true,
            IsTwoFactorEnabled = true,
        };
        adminRepo
            .GetWithRolesAsync(targetId, Arg.Any<CancellationToken>())
            .Returns(protectedTarget);
        var protectedRes = await handler.Handle(
            new ResetAdminMfaCommand("enc-target", "Test"),
            CancellationToken.None
        );
        protectedRes.IsFailure.Should().BeTrue();
        protectedRes.Error.Code.Should().Be(ErrorCodes.AdminProtected);

        // 2. Privilege ceiling blocked (target holds a permission caller lacks)
        var privilegedTarget = new AdminEntity
        {
            Id = targetId,
            TenantId = tenantId,
            Username = "higher",
            Email = "higher@acme.test",
            IsProtected = false,
            IsTwoFactorEnabled = true,
        };
        adminRepo
            .GetWithRolesAsync(targetId, Arg.Any<CancellationToken>())
            .Returns(privilegedTarget);
        secSvc
            .ExtractTokenData(privilegedTarget)
            .Returns(
                new TokenGenerationModel(
                    ["TENANT_SUPER_ADMIN"],
                    ["admins.update", "roles.delete"],
                    tenantId,
                    "/1/",
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    false
                )
            );

        var ceilingRes = await handler.Handle(
            new ResetAdminMfaCommand("enc-target", "Privilege check"),
            CancellationToken.None
        );
        ceilingRes.IsFailure.Should().BeTrue();
        ceilingRes.Error.Code.Should().Be(ErrorCodes.PermissionEscalation);

        // 3. Valid reset with RevokePasskeys = true
        var validTarget = new AdminEntity
        {
            Id = targetId,
            TenantId = tenantId,
            Username = "junior",
            Email = "junior@acme.test",
            IsProtected = false,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "SECRET",
        };
        var passkey = new AdminPasskey
        {
            Id = Guid.NewGuid(),
            AdminId = targetId,
            CredentialId = "cred-1",
            PublicKey = "pk-1",
            DeviceName = "YubiKey",
        };
        adminRepo.GetWithRolesAsync(targetId, Arg.Any<CancellationToken>()).Returns(validTarget);
        adminRepo
            .GetByIdTrackedIgnoreFiltersAsync(targetId, Arg.Any<CancellationToken>())
            .Returns(validTarget);
        secSvc
            .ExtractTokenData(validTarget)
            .Returns(
                new TokenGenerationModel(
                    ["VIEWER"],
                    ["admins.update"],
                    tenantId,
                    "/1/2/3/",
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    false
                )
            );
        passkeyRepo.GetByAdminIdAsync(targetId, Arg.Any<CancellationToken>()).Returns([passkey]);

        var okRes = await handler.Handle(
            new ResetAdminMfaCommand("enc-target", "Device stolen", RevokePasskeys: true),
            CancellationToken.None
        );

        okRes.IsSuccess.Should().BeTrue();
        validTarget.IsTwoFactorEnabled.Should().BeFalse();
        validTarget.RequireMfaReEnrollment.Should().BeTrue();
        passkey.IsDeleted.Should().BeTrue();
        await refreshRepo
            .Received(1)
            .RevokeAllForAdminAsync(targetId, Arg.Any<string>(), Arg.Any<CancellationToken>());
        await revCache.Received(1).MarkRevokedAsync(targetId, Arg.Any<CancellationToken>());
        await sudo.Received(1).LockAsync(targetId, Arg.Any<CancellationToken>());
        hubSubs.Received(1).RequestAdminRevocation(targetId);
        await audit
            .Received(1)
            .LogSecurityEventAsync(
                AuditEventTypes.TwoFactorResetByAdmin,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task SessionIssuerAndConfirm2FA_ShouldHonorAndClearRequireMfaReEnrollment()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var l = CreateLocalizer();
        var admin = new AdminEntity
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "mfa-reset-admin",
            Email = "mfa@acme.test",
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = false,
            RequireMfaReEnrollment = true,
            Tenant = new TenantEntity
            {
                Id = tenantId,
                Code = "ACME",
                Name = "Acme",
                IsActive = true,
            },
        };

        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        adminRepo
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(admin);

        var passkeyRepo = Substitute.For<IAdminPasskeyRepository>();
        passkeyRepo.GetByAdminIdAsync(adminId, Arg.Any<CancellationToken>()).Returns([]);

        var jwt = Substitute.For<IJwtService>();
        jwt.GenerateAdminToken(
                default,
                default!,
                default,
                default,
                default,
                default,
                default,
                default,
                default
            )
            .ReturnsForAnyArgs("jwt-mfa-enroll");
        jwt.GenerateRefreshToken().Returns("rt-1");
        jwt.ExpiryMinutes.Returns(30);

        var secSvc = Substitute.For<IAdminSecurityService>();
        secSvc
            .ExtractTokenData(admin)
            .Returns(
                new TokenGenerationModel(
                    ["VIEWER"],
                    ["dashboard.view"],
                    tenantId,
                    "/1/",
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    false
                )
            );
        var policySvc = Substitute.For<ISecurityPolicyService>();
        policySvc
            .GetEffectivePolicyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new EffectiveSecurityPolicyDto(
                    tenantId,
                    new PasswordPolicyDto(8, 128, false, false, false, false, null, 0, false),
                    new LockoutPolicyDto(5, 15),
                    new MfaPolicyDto(Require2FA: false),
                    new SessionPolicyDto(30, 7, 60, null),
                    new VerificationPolicyDto(30, 10, 3, 15, 5, 60)
                )
            );
        var mapper = Substitute.For<IMapper>();
        mapper
            .Map<Identity.Application.DTOs.Admin.AdminResponse>(admin)
            .Returns((Identity.Application.DTOs.Admin.AdminResponse)null!);

        var issuer = new SessionIssuerService(
            adminRepo,
            Substitute.For<ICustomerAccountRepository>(),
            Substitute.For<IRefreshTokenRepository>(),
            passkeyRepo,
            jwt,
            secSvc,
            Substitute.For<IAdminPermissionCache>(),
            policySvc,
            Substitute.For<ITwoFactorPendingTicketService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            mapper,
            l,
            NullLogger<SessionIssuerService>.Instance
        );

        var sessionRes = await issuer.IssueAdminSessionAsync(
            new AdminSessionIssueRequest(Admin: admin, EnforceMfaChallenge: false),
            CancellationToken.None
        );

        sessionRes.IsSuccess.Should().BeTrue();
        sessionRes.Value.Tokens.RequireMfaEnrollment.Should().BeTrue();

        // Confirm2FA clears RequireMfaReEnrollment
        admin.TwoFactorSecret = "SECRET-TOTP";
        var tfa = Substitute.For<ITfaService>();
        tfa.VerifyCode("SECRET-TOTP", "123456").Returns(true);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.IsImpersonating.Returns(false);

        var confirmHandler = new Confirm2FACommandHandler(
            adminRepo,
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            l,
            currentUser: currentUser
        );
        var confirmRes = await confirmHandler.Handle(
            new Confirm2FACommand(adminId, "123456"),
            CancellationToken.None
        );
        confirmRes.IsSuccess.Should().BeTrue();
        admin.RequireMfaReEnrollment.Should().BeFalse();
    }

    [Fact]
    public async Task UnlockUser_ShouldAuditAndNotifyTargetUser()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var l = CreateLocalizer();
        var user = new CustomerAccountEntity
        {
            Id = userId,
            TenantId = tenantId,
            Username = "member1",
            Email = "member1@acme.test",
            FailedLoginAttempts = 5,
            LockoutEnd = DateTime.UtcNow.AddMinutes(30),
        };
        var userRepo = Substitute.For<ICustomerAccountRepository>();
        userRepo.GetByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-user").Returns(userId);
        var scope = Substitute.For<IDataScopeService>();
        scope
            .GetAccessibleTenantIdsAsync("customer-accounts.unlock", Arg.Any<CancellationToken>())
            .Returns([tenantId]);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(actorId);
        currentUser.IsImpersonating.Returns(false);
        var audit = Substitute.For<IAuditService>();
        var notif = Substitute.For<INotificationService>();
        var emailSender = Substitute.For<IEmailSender>();
        emailSender.ForRole(Arg.Any<EmailSenderRole>()).Returns(emailSender);

        var handler = new UnlockCustomerAccountCommandHandler(
            userRepo,
            enc,
            Substitute.For<IIdentityUnitOfWork>(),
            scope,
            l,
            currentUser,
            audit,
            notif,
            emailSender
        );

        var res = await handler.Handle(
            new UnlockCustomerAccountCommand("enc-user", "Identity verified via call"),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        user.LockoutEnd.Should().BeNull();
        user.FailedLoginAttempts.Should().Be(0);
        await audit
            .Received(1)
            .LogSecurityEventAsync(
                AuditEventTypes.UserUnlockedByAdmin,
                Arg.Is<string>(s => s.Contains("Identity verified via call")),
                Arg.Any<CancellationToken>()
            );
        await notif
            .Received(1)
            .SendAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                NotificationType.Info,
                NotificationTarget.User,
                userId: userId,
                tenantId: tenantId,
                category: NotificationCategory.Security,
                actionUrl: "/account/security",
                ct: Arg.Any<CancellationToken>()
            );
        await emailSender
            .Received(1)
            .SendEmailAsync(
                "member1@acme.test",
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task AuthOriginPolicyEvaluator_ShouldEnforceTenantAndPlatformBoundariesFailClosed()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var domainRepo = Substitute.For<ITenantDomainRepository>();
        domainRepo
            .GetActiveVerifiedByDomainAsync("portal.acme.com", Arg.Any<CancellationToken>())
            .Returns(
                new TenantDomain
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantA,
                    Domain = "portal.acme.com",
                    Type = "custom",
                    IsVerified = true,
                    IsActive = true,
                    Tenant = new TenantEntity
                    {
                        Id = tenantA,
                        Code = "acme",
                        IsActive = true,
                    },
                }
            );
        var audit = Substitute.For<IAuditService>();
        var evaluator = new AuthOriginPolicyEvaluator(
            domainRepo,
            Microsoft.Extensions.Options.Options.Create(
                new TenancySettings
                {
                    FrontendBaseUrl = "https://scripe.admin.scripe.org",
                    DevFrontendBaseUrl = "http://localhost:3000",
                }
            ),
            audit
        );

        // Central host allowed for platform admin
        (
            await evaluator.ValidateAdminLoginOriginAsync(
                "https://scripe.admin.scripe.org",
                null,
                null
            )
        )
            .Should()
            .BeNull();

        // Platform admin blocked on tenant subdomain and custom domain
        var platformOnSub = await evaluator.ValidateAdminLoginOriginAsync(
            "https://acme.admin.scripe.org",
            null,
            null
        );
        platformOnSub.Should().NotBeNull();

        var platformOnCustom = await evaluator.ValidateRefreshOriginAsync(
            "https://portal.acme.com",
            null,
            null,
            isAdmin: true
        );
        platformOnCustom.Should().NotBeNull();

        // Cross-tenant origin blocked
        var tenantBOnTenantA = await evaluator.ValidateRefreshOriginAsync(
            "https://portal.acme.com",
            tenantB,
            "beta",
            isAdmin: true
        );
        tenantBOnTenantA.Should().NotBeNull();

        var tenantBOnSubA = await evaluator.ValidateAdminLoginOriginAsync(
            "https://acme.admin.scripe.org",
            tenantB,
            "beta"
        );
        tenantBOnSubA.Should().NotBeNull();

        // Unverified arbitrary origin fails closed
        var unknownOrigin = await evaluator.ValidateRefreshOriginAsync(
            "https://attacker.example",
            tenantA,
            "acme",
            isAdmin: true
        );
        unknownOrigin.Should().NotBeNull();

        // Matching tenant subdomain and verified custom domain succeed
        (
            await evaluator.ValidateRefreshOriginAsync(
                "https://acme.admin.scripe.org",
                tenantA,
                "acme",
                true
            )
        )
            .Should()
            .BeNull();
        (
            await evaluator.ValidateRefreshOriginAsync(
                "https://portal.acme.com",
                tenantA,
                "acme",
                true
            )
        )
            .Should()
            .BeNull();

        await audit
            .Received(5)
            .LogSecurityEventAsync(
                AuditEventTypes.AccessDenied,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Fido2PasskeyService_ShouldBindVerifiedCustomDomainsToExactRpIdAndOwningTenant()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var domainRepo = Substitute.For<ITenantDomainRepository>();
        var customDomain = new TenantDomain
        {
            Id = Guid.NewGuid(),
            TenantId = tenantA,
            Domain = "auth.acmeclub.com",
            Type = "custom",
            IsVerified = true,
            IsActive = true,
            Tenant = new TenantEntity
            {
                Id = tenantA,
                Code = "acme",
                IsActive = true,
            },
        };
        domainRepo
            .GetActiveVerifiedByDomainAsync("auth.acmeclub.com", Arg.Any<CancellationToken>())
            .Returns(customDomain);
        domainRepo
            .GetByDomainAsync("auth.acmeclub.com", Arg.Any<CancellationToken>())
            .Returns(customDomain);

        var httpCtx = new DefaultHttpContext();
        httpCtx.Request.Headers.Origin = "https://auth.acmeclub.com";
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(httpCtx);

        var svc = new Fido2PasskeyService(
            new ConfigurationBuilder().Build(),
            accessor,
            NullLogger<Fido2PasskeyService>.Instance,
            Microsoft.Extensions.Options.Options.Create(
                new WebAuthnOptions
                {
                    RpId = "scripe.org",
                    Origin = "https://scripe.admin.scripe.org",
                    AllowedOrigins = ["https://*.admin.scripe.org"],
                }
            ),
            tenantDomainRepository: domainRepo,
            tenancySettings: Microsoft.Extensions.Options.Options.Create(
                new TenancySettings { FrontendBaseUrl = "https://scripe.admin.scripe.org" }
            )
        );

        var beginRes = await svc.BeginRegistrationWithModeAsync(
            Guid.NewGuid(),
            "owner",
            "Owner",
            []
        );
        beginRes.ResolvedOrigin.Should().Be("https://auth.acmeclub.com");
        // RP ID strictly bound to exact custom domain host (never parent wildcard or scripe.org)
        beginRes.Options.RpId.Should().Be("auth.acmeclub.com");

        // Owning tenant succeeds
        await svc.ValidateCeremonyOriginForTenantAsync("https://auth.acmeclub.com", tenantA);

        // Other tenant or platform admin rejected fail-closed
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.ValidateCeremonyOriginForTenantAsync("https://auth.acmeclub.com", tenantB)
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.ValidateCeremonyOriginForTenantAsync("https://auth.acmeclub.com", null)
        );
    }

    [Fact]
    public async Task TenantDomainRevalidationJob_ShouldDeactivateAndEvictAfterThresholdOrRecoveryReset()
    {
        var tenantId = Guid.NewGuid();
        var domain = new TenantDomain
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Domain = "portal.acme.com",
            Type = "custom",
            IsVerified = true,
            IsActive = true,
            VerificationToken = "tok-1",
            VerifiedAt = DateTime.UtcNow.AddDays(-5),
            Tenant = new TenantEntity
            {
                Id = tenantId,
                Code = "acme",
                IsActive = true,
            },
        };
        var domainRepo = Substitute.For<ITenantDomainRepository>();
        domainRepo
            .GetActiveVerifiedCustomDomainsAsync(Arg.Any<CancellationToken>())
            .Returns([domain]);
        var dns = Substitute.For<IDnsVerificationService>();
        dns.VerifyDomainAsync(
                "portal.acme.com",
                "tok-1",
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new DnsVerificationResult(false, false, false, null, "TXT missing"));
        var originEval = Substitute.For<IVerifiedOriginEvaluator>();
        var uow = Substitute.For<IUnitOfWork>();
        var audit = Substitute.For<IAuditService>();
        var notif = Substitute.For<INotificationService>();

        var job = new TenantDomainRevalidationJob(
            domainRepo,
            dns,
            originEval,
            uow,
            Microsoft.Extensions.Options.Options.Create(new TenancySettings()),
            NullLogger<TenantDomainRevalidationJob>.Instance,
            audit,
            notif
        );

        // Failures 1 & 2 stay verified in grace window
        await job.ExecuteAsync();
        await job.ExecuteAsync();
        domain.RevalidationFailureCount.Should().Be(2);
        domain.IsVerified.Should().BeTrue();

        // Failure 3 reaches threshold -> revokes & evicts & notifies
        await job.ExecuteAsync();
        domain.RevalidationFailureCount.Should().Be(3);
        domain.IsVerified.Should().BeFalse();
        await originEval
            .Received(1)
            .EvictDomainAsync("portal.acme.com", Arg.Any<CancellationToken>());
        await audit
            .Received(1)
            .LogSecurityEventAsync(
                AuditEventTypes.TenantDomainDeactivatedDnsLoss,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
        await notif
            .Received(1)
            .SendAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                NotificationType.Warning,
                NotificationTarget.Role,
                tenantId: tenantId,
                category: NotificationCategory.Security,
                actionUrl: "/settings/domains",
                ct: Arg.Any<CancellationToken>()
            );

        // Recovery clears failure state
        domain.IsVerified = true;
        dns.VerifyDomainAsync(
                "portal.acme.com",
                "tok-1",
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new DnsVerificationResult(true, true, true, "tok-1", null));
        await job.ExecuteAsync();
        domain.RevalidationFailureCount.Should().Be(0);
        domain.RevalidationFailedSinceUtc.Should().BeNull();
    }
}
