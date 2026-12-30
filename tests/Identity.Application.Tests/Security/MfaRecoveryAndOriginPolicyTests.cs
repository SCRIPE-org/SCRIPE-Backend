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
using Identity.Application.Commands.Auth;
using Identity.Application.Commands.CustomerAccount;
using Identity.Application.Commands.User;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.BackgroundJobs;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;
using CustomerAccountEntity = Identity.Domain.Entities.CustomerAccount;
using TenantEntity = Identity.Domain.Entities.Tenant;

namespace Identity.Application.Tests.Security;

/// <summary>
/// Security regression tests covering formal delegated MFA recovery reset &amp; unlock hardening
/// (<c>PWD-07</c>), user/refresh origin isolation (<c>USER-CROSS-ORIGIN-01</c>, <c>USER-ORIGIN-02</c>),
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
    public async Task ResetUserMfa_ShouldBlockProtectedAndHigherPrivilegeTargets_AndForceReEnrollmentOnReset()
    {
        var tenantId = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var l = CreateLocalizer();

        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-target").Returns(targetId);

        var scope = Substitute.For<IDataScopeService>();
        scope
            .GetAccessibleTenantIdsAsync("users.update", Arg.Any<CancellationToken>())
            .Returns([tenantId]);

        var userRepo = Substitute.For<IUserRepository>();
        var passkeyRepo = Substitute.For<IUserPasskeyRepository>();
        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var revCache = Substitute.For<IAccountRevocationCache>();
        var hubSubs = Substitute.For<IAuditHubSubscriptionRegistry>();
        var sudo = Substitute.For<ISudoService>();
        var audit = Substitute.For<IAuditService>();
        var emailSender = Substitute.For<IEmailSender>();
        emailSender.ForRole(Arg.Any<EmailSenderRole>()).Returns(emailSender);
        var secSvc = Substitute.For<IUserSecurityService>();

        var caller = Substitute.For<ICurrentUser>();
        caller.Id.Returns(callerId);
        caller.IsImpersonating.Returns(false);
        caller.IsSystemProtectedUser.Returns(false);
        caller.IsSuperUser.Returns(false);
        caller.TenantId.Returns(tenantId);
        caller.TenantHierarchyPath.Returns("/1/2/");
        caller.Permissions.Returns(["users.update"]);
        caller.HasPermission("users.update").Returns(true);
        caller.HasPermissionForTenant("users.update", tenantId).Returns(true);

        var handler = new ResetUserMfaCommandHandler(
            userRepo,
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
            NullLogger<ResetUserMfaCommandHandler>.Instance,
            passkeyRepo,
            sudo
        );

        // 1. IsProtected blocked
        var protectedTarget = new User
        {
            Id = targetId,
            TenantId = tenantId,
            Username = "owner",
            Email = "owner@acme.test",
            IsProtected = true,
            IsTwoFactorEnabled = true,
        };
        userRepo
            .GetWithRolesAsync(targetId, Arg.Any<CancellationToken>())
            .Returns(protectedTarget);
        var protectedRes = await handler.Handle(
            new ResetUserMfaCommand("enc-target", "Test"),
            CancellationToken.None
        );
        protectedRes.IsFailure.Should().BeTrue();
        protectedRes.Error.Code.Should().Be(ErrorCodes.UserProtected);

        // 2. Privilege ceiling blocked (target holds a permission caller lacks)
        var privilegedTarget = new User
        {
            Id = targetId,
            TenantId = tenantId,
            Username = "higher",
            Email = "higher@acme.test",
            IsProtected = false,
            IsTwoFactorEnabled = true,
        };
        userRepo
            .GetWithRolesAsync(targetId, Arg.Any<CancellationToken>())
            .Returns(privilegedTarget);
        secSvc
            .ExtractTokenData(privilegedTarget)
            .Returns(
                new TokenGenerationModel(
                    ["TENANT_SUPER_USER"],
                    ["users.update", "roles.delete"],
                    tenantId,
                    "/1/",
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    false
                )
            );

        var ceilingRes = await handler.Handle(
            new ResetUserMfaCommand("enc-target", "Privilege check"),
            CancellationToken.None
        );
        ceilingRes.IsFailure.Should().BeTrue();
        ceilingRes.Error.Code.Should().Be(ErrorCodes.PermissionEscalation);

        // 3. Valid reset with RevokePasskeys = true
        var validTarget = new User
        {
            Id = targetId,
            TenantId = tenantId,
            Username = "junior",
            Email = "junior@acme.test",
            IsProtected = false,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "SECRET",
        };
        var passkey = new UserPasskey
        {
            Id = Guid.NewGuid(),
            UserId = targetId,
            CredentialId = "cred-1",
            PublicKey = "pk-1",
            DeviceName = "YubiKey",
        };
        userRepo.GetWithRolesAsync(targetId, Arg.Any<CancellationToken>()).Returns(validTarget);
        userRepo
            .GetByIdTrackedIgnoreFiltersAsync(targetId, Arg.Any<CancellationToken>())
            .Returns(validTarget);
        secSvc
            .ExtractTokenData(validTarget)
            .Returns(
                new TokenGenerationModel(
                    ["VIEWER"],
                    ["users.update"],
                    tenantId,
                    "/1/2/3/",
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    false
                )
            );
        passkeyRepo.GetByUserIdAsync(targetId, Arg.Any<CancellationToken>()).Returns([passkey]);

        var okRes = await handler.Handle(
            new ResetUserMfaCommand("enc-target", "Device stolen", RevokePasskeys: true),
            CancellationToken.None
        );

        okRes.IsSuccess.Should().BeTrue();
        validTarget.IsTwoFactorEnabled.Should().BeFalse();
        validTarget.RequireMfaReEnrollment.Should().BeTrue();
        passkey.IsDeleted.Should().BeTrue();
        await refreshRepo
            .Received(1)
            .RevokeAllForUserAsync(targetId, Arg.Any<string>(), Arg.Any<CancellationToken>());
        await revCache.Received(1).MarkRevokedAsync(targetId, Arg.Any<CancellationToken>());
        await sudo.Received(1).LockAsync(targetId, Arg.Any<CancellationToken>());
        hubSubs.Received(1).RequestUserRevocation(targetId);
        await audit
            .Received(1)
            .LogSecurityEventAsync(
                AuditEventTypes.TwoFactorResetByUser,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task SessionIssuerAndConfirm2FA_ShouldHonorAndClearRequireMfaReEnrollment()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var l = CreateLocalizer();
        var operationalUser = new User
        {
            Id = userId,
            TenantId = tenantId,
            Username = "mfa-reset-user",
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

        var userRepo = Substitute.For<IUserRepository>();
        userRepo.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(operationalUser);
        userRepo
            .GetByIdTrackedIgnoreFiltersAsync(userId, Arg.Any<CancellationToken>())
            .Returns(operationalUser);

        var passkeyRepo = Substitute.For<IUserPasskeyRepository>();
        passkeyRepo.GetByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns([]);

        var jwt = Substitute.For<IJwtService>();
        jwt.GenerateUserToken(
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

        var secSvc = Substitute.For<IUserSecurityService>();
        secSvc
            .ExtractTokenData(operationalUser)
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
            .Map<Identity.Application.DTOs.User.UserResponse>(operationalUser)
            .Returns((Identity.Application.DTOs.User.UserResponse)null!);

        var issuer = new SessionIssuerService(
            userRepo,
            Substitute.For<ICustomerAccountRepository>(),
            Substitute.For<IRefreshTokenRepository>(),
            passkeyRepo,
            jwt,
            secSvc,
            Substitute.For<IUserPermissionCache>(),
            policySvc,
            Substitute.For<ITwoFactorPendingTicketService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            mapper,
            l,
            NullLogger<SessionIssuerService>.Instance
        );

        var sessionRes = await issuer.IssueUserSessionAsync(
            new UserSessionIssueRequest(User: operationalUser, EnforceMfaChallenge: false),
            CancellationToken.None
        );

        sessionRes.IsSuccess.Should().BeTrue();
        sessionRes.Value.Tokens.RequireMfaEnrollment.Should().BeTrue();

        // Confirm2FA clears RequireMfaReEnrollment
        operationalUser.TwoFactorSecret = "SECRET-TOTP";
        var tfa = Substitute.For<ITfaService>();
        tfa.VerifyCode("SECRET-TOTP", "123456").Returns(true);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(userId);
        currentUser.IsImpersonating.Returns(false);

        var confirmHandler = new Confirm2FACommandHandler(
            userRepo,
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            l,
            currentUser: currentUser
        );
        var confirmRes = await confirmHandler.Handle(
            new Confirm2FACommand(userId, "123456"),
            CancellationToken.None
        );
        confirmRes.IsSuccess.Should().BeTrue();
        operationalUser.RequireMfaReEnrollment.Should().BeFalse();
    }

    [Theory]
    [InlineData("member1@acme.test")]
    [InlineData(null)]
    public async Task UnlockCustomerAccount_OnlyNotifiesTheCustomerAndAuditsTheActor(string? email)
    {
        var customerAccountId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var l = CreateLocalizer();
        var customerAccount = new CustomerAccountEntity
        {
            Id = customerAccountId,
            TenantId = tenantId,
            Username = "member1",
            Email = email,
            FailedLoginAttempts = 5,
            LockoutEnd = DateTime.UtcNow.AddMinutes(30),
        };
        var customerAccountRepo = Substitute.For<ICustomerAccountRepository>();
        customerAccountRepo.GetByIdAsync(customerAccountId, Arg.Any<CancellationToken>()).Returns(customerAccount);
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-customer").Returns(customerAccountId);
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

        // A matching GUID in the operational directory must never receive the customer notice.
        await using var services = new ServiceCollection()
            .AddSingleton(customerAccountRepo)
            .AddSingleton(enc)
            .AddSingleton(Substitute.For<IIdentityUnitOfWork>())
            .AddSingleton(scope)
            .AddSingleton(l)
            .AddSingleton(currentUser)
            .AddSingleton(audit)
            .AddSingleton(notif)
            .AddSingleton(emailSender)
            .BuildServiceProvider();
        var handler = ActivatorUtilities.CreateInstance<UnlockCustomerAccountCommandHandler>(services);

        var res = await handler.Handle(
            new UnlockCustomerAccountCommand("enc-customer", "Identity verified via call"),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        customerAccount.LockoutEnd.Should().BeNull();
        customerAccount.FailedLoginAttempts.Should().Be(0);
        Assert.Empty(notif.ReceivedCalls());
        await audit
            .Received(1)
            .LogSecurityEventAsync(
                "CustomerAccountUnlockedByUser",
                Arg.Is<string>(s =>
                    s.Contains("Identity verified via call")
                    && s.Contains("TargetCustomerAccountId")
                    && s.Contains(customerAccountId.ToString())
                    && s.Contains("ActorUserId")
                    && s.Contains(actorId.ToString())
                ),
                Arg.Any<CancellationToken>()
            );
        if (email is null)
        {
            Assert.Empty(emailSender.ReceivedCalls());
            return;
        }

        emailSender.Received(1).ForRole(EmailSenderRole.Security);
        await emailSender
            .Received(1)
            .SendEmailAsync(
                email,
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

        // Central host allowed for platform user
        (
            await evaluator.ValidateUserLoginOriginAsync(
                "https://scripe.admin.scripe.org",
                null,
                null
            )
        )
            .Should()
            .BeNull();

        // Platform user blocked on tenant subdomain and custom domain
        var platformOnSub = await evaluator.ValidateUserLoginOriginAsync(
            "https://acme.admin.scripe.org",
            null,
            null
        );
        platformOnSub.Should().NotBeNull();

        var platformOnCustom = await evaluator.ValidateRefreshOriginAsync(
            "https://portal.acme.com",
            null,
            null,
            isOperationalUser: true
        );
        platformOnCustom.Should().NotBeNull();

        // Cross-tenant origin blocked
        var tenantBOnTenantA = await evaluator.ValidateRefreshOriginAsync(
            "https://portal.acme.com",
            tenantB,
            "beta",
            isOperationalUser: true
        );
        tenantBOnTenantA.Should().NotBeNull();

        var tenantBOnSubA = await evaluator.ValidateUserLoginOriginAsync(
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
            isOperationalUser: true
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

        // Other tenant or platform user rejected fail-closed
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
