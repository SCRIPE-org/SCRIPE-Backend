using System.Security.Claims;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Commands.CustomerAccount;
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
/// Security unit tests verifying <see cref="SudoService"/> backup-code consumption, TOTP replay defense,
/// and recursive ancestor <c>Require2FA</c>; <see cref="Verify2FACommandHandler"/> tenant/activation and
/// lockout hardening (<c>MED-04</c>/<c>HIGH-03</c>); and <see cref="CustomerAccountLoginCommandHandler"/> 2FA ticket,
/// login audit, and password-expiry parity (<c>HIGH-14</c>/<c>MED-01</c>).
/// </summary>
public sealed class TenantLockoutAndMfaHardeningTests
{
    private readonly IDistributedCache _cache = new MemoryDistributedCache(
        Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions())
    );
    private readonly IUserRepository _userRepo = Substitute.For<IUserRepository>();
    private readonly ICustomerAccountRepository _customerAccountRepo =
        Substitute.For<ICustomerAccountRepository>();
    private readonly IRefreshTokenRepository _refreshRepo =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IUserPasskeyRepository _passkeyRepo = Substitute.For<IUserPasskeyRepository>();
    private readonly ITenantRepository _tenantRepo = Substitute.For<ITenantRepository>();
    private readonly IPasswordHasher _hasher = Substitute.For<IPasswordHasher>();
    private readonly ITfaService _tfa = Substitute.For<ITfaService>();
    private readonly IIdentityUnitOfWork _uow = Substitute.For<IIdentityUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IAuditService _audit = Substitute.For<IAuditService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();

    private SudoService CreateSudo(
        ISecurityPolicyService? policy = null,
        IDistributedLock? distLock = null
    )
    {
        var accessor = new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(
                    new ClaimsIdentity([new Claim("jti", "sid-test")], "Test")
                ),
            },
        };
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.IsOperationalUser.Returns(true);
        _currentUser.IsImpersonating.Returns(false);
        _currentUser.GetClaim("jti").Returns("sid-test");
        return new SudoService(
            _cache,
            _userRepo,
            _passkeyRepo,
            Substitute.For<IWebAuthnChallengeRepository>(),
            _tenantRepo,
            _hasher,
            _tfa,
            Substitute.For<IWebAuthnService>(),
            _uow,
            _currentUser,
            _audit,
            Microsoft.Extensions.Options.Options.Create(
                new JwtOptions { Secret = "sudo-unit-test-signing-key-32-chars!" }
            ),
            NullLogger<SudoService>.Instance,
            accessor,
            null,
            policy,
            distLock
        );
    }

    [Fact]
    public async Task SudoService_ShouldConsumeBackupCodeOnce_PreventReplay_AndEnforceRecursiveAncestorRequire2FA()
    {
        var userId = Guid.NewGuid();
        var childTenantId = Guid.NewGuid();
        var parentTenantId = Guid.NewGuid();
        var childTenant = new Tenant
        {
            Id = childTenantId,
            ParentTenantId = parentTenantId,
            Settings = null,
        };
        var parentTenant = new Tenant
        {
            Id = parentTenantId,
            Settings = new TenantSettings { TenantId = parentTenantId, Require2FA = true },
        };
        _tenantRepo
            .GetByIdAsync(childTenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(childTenant);
        _tenantRepo
            .GetByIdAsync(parentTenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(parentTenant);

        var operationalUser = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            TenantId = childTenantId,
            Username = "sudo-adm",
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "SECRET",
            BackupCodesJson = "[\"HASH-BAK1\"]",
        };
        _currentUser.Id.Returns(userId);
        _userRepo.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(operationalUser);
        _userRepo
            .GetByIdTrackedIgnoreFiltersAsync(userId, Arg.Any<CancellationToken>())
            .Returns(operationalUser);
        _passkeyRepo.GetByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns([]);
        _tfa.HashBackupCode("BAK-1").Returns("HASH-BAK1");
        _tfa.VerifyCode("SECRET", "654321").Returns(true);
        _tfa.HashCode("654321").Returns("HASH-654321");

        var sudo = CreateSudo();

        var passwordDowngrade = await sudo.VerifyAndIssueAsync(
            userId,
            new VerifySudoRequest("password", Password: "pw")
        );
        passwordDowngrade.IsFailure.Should().BeTrue();
        passwordDowngrade.Error.Code.Should().Be("Identity.SudoPolicyDowngradeRefused");

        var backupOk = await sudo.VerifyAndIssueAsync(
            userId,
            new VerifySudoRequest("totp", TotpCode: "BAK-1")
        );
        backupOk.IsSuccess.Should().BeTrue();
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());

        var backupReplay = await sudo.VerifyAndIssueAsync(
            userId,
            new VerifySudoRequest("totp", TotpCode: "BAK-1")
        );
        backupReplay.IsFailure.Should().BeTrue();
        backupReplay.Error.Code.Should().Be("Identity.SudoVerificationFailed");

        var totpFirst = await sudo.VerifyAndIssueAsync(
            userId,
            new VerifySudoRequest("totp", TotpCode: "654321")
        );
        totpFirst.IsSuccess.Should().BeTrue();
        var totpReplay = await sudo.VerifyAndIssueAsync(
            userId,
            new VerifySudoRequest("totp", TotpCode: "654321")
        );
        totpReplay.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task Verify2FA_ShouldBlockDeletedTenant_AndLockOutUsingSecurityPolicyThresholds_WithAlert()
    {
        _l[Arg.Any<string>(), Arg.Any<object[]>()].Returns(c => (string)c[0]);
        _l[Arg.Any<string>()].Returns(c => (string)c[0]);
        var jwt = Substitute.For<IJwtService>();
        var emailSender = Substitute.For<IEmailSender>();
        emailSender.ForRole(Arg.Any<EmailSenderRole>()).Returns(emailSender);
        var policySvc = Substitute.For<ISecurityPolicyService>();
        var idEnc = Substitute.For<IIdEncryptionService>();
        var tenantId = Guid.NewGuid();
        var operationalUser = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "2fa-adm",
            Email = "2fa@t.test",
            PasswordHash = "h",
            TenantId = tenantId,
            IsActive = true,
            IsAccountActivated = false,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "S",
            Tenant = new Tenant
            {
                Id = tenantId,
                IsActive = true,
                IsDeleted = false,
            },
        };
        _userRepo
            .GetByIdentifierForLoginAsync("2fa-adm", tenantId, Arg.Any<CancellationToken>())
            .Returns(operationalUser);
        idEnc.TryDecrypt("enc-t").Returns(tenantId);
        policySvc
            .GetEffectivePolicyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new EffectiveSecurityPolicyDto(
                    tenantId,
                    new PasswordPolicyDto(8, 128, false, false, false, false, null, 0, false),
                    new LockoutPolicyDto(MaxAttempts: 2, LockoutMinutes: 20),
                    new MfaPolicyDto(false),
                    new SessionPolicyDto(60, 7, 60, null),
                    new VerificationPolicyDto(15, 15, 3, 15, 5, 60)
                )
            );

        var handler = new Verify2FACommandHandler(
            _userRepo,
            _refreshRepo,
            _hasher,
            jwt,
            _tfa,
            _uow,
            Substitute.For<IUserSecurityService>(),
            Substitute.For<IUserPermissionCache>(),
            _audit,
            Microsoft.Extensions.Options.Options.Create(new SecurityOptions()),
            _l,
            Substitute.For<IMapper>(),
            idEnc,
            Substitute.For<ISubscriptionStatusProvider>(),
            Substitute.For<ITwoFactorPendingTicketService>(),
            null,
            policySvc,
            emailSender
        );

        var unactivated = await handler.Handle(
            new Verify2FACommand("2fa-adm", "pw", "000000", "enc-t"),
            CancellationToken.None
        );
        unactivated.IsFailure.Should().BeTrue();
        unactivated.Error.Code.Should().Be(ErrorCodes.AccountNotActivated);

        operationalUser.IsAccountActivated = true;
        operationalUser.Tenant.IsDeleted = true;
        var deletedTenant = await handler.Handle(
            new Verify2FACommand("2fa-adm", "pw", "000000", "enc-t"),
            CancellationToken.None
        );
        deletedTenant.IsFailure.Should().BeTrue();
        deletedTenant.Error.Code.Should().Be(ErrorCodes.AccountDeactivated);

        operationalUser.Tenant.IsDeleted = false;
        _hasher.Verify("pw", "h").Returns(true);
        _tfa.VerifyCode("S", "000000").Returns(false);

        var bad1 = await handler.Handle(
            new Verify2FACommand("2fa-adm", "pw", "000000", "enc-t"),
            CancellationToken.None
        );
        bad1.IsFailure.Should().BeTrue();
        operationalUser.FailedLoginAttempts.Should().Be(1);
        operationalUser.LockoutEnd.Should().BeNull();

        var bad2 = await handler.Handle(
            new Verify2FACommand("2fa-adm", "pw", "000000", "enc-t"),
            CancellationToken.None
        );
        bad2.IsFailure.Should().BeTrue();
        operationalUser.LockoutEnd.Should().NotBeNull();
        await _audit
            .Received()
            .LogLoginAttemptAsync(
                "2fa-adm",
                false,
                true,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
        await emailSender
            .Received(1)
            .SendTemplatedEmailAsync(
                "2fa@t.test",
                "SecurityAlert",
                Arg.Any<Dictionary<string, string>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task CustomerAccountLockoutAuditIdentifiesTheCustomerSubject()
    {
        var customerAccount = new CustomerAccount
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            Username = "member1",
        };

        await AccountLockoutRecordingHelper.RecordCustomerAccountFailureAsync(
            customerAccount,
            "Invalid verification code",
            null,
            _uow,
            _audit,
            fallbackMaxAttempts: 1
        );

        await _audit
            .Received(1)
            .LogSecurityEventAsync(
                Core.Domain.Entities.AuditEventTypes.AccountLocked,
                Arg.Is<string>(details =>
                    details.StartsWith(
                        "Customer account 'member1' locked",
                        StringComparison.Ordinal
                    )
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task CustomerAccountLogin_ShouldIssuePending2FATicket_EnforceTenantLockout_AndLogLoginAttempts()
    {
        _l[Arg.Any<string>(), Arg.Any<object[]>()].Returns(c => (string)c[0]);
        _l[Arg.Any<string>()].Returns(c => (string)c[0]);
        var tenantId = Guid.NewGuid();
        var customerAccount = new CustomerAccount
        {
            Id = Guid.NewGuid(),
            Username = "member1",
            Email = "m@t.test",
            PasswordHash = "uh",
            TenantId = tenantId,
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
            Tenant = new Tenant { Id = tenantId, IsActive = true },
        };
        _customerAccountRepo
            .GetByUsernameOrEmailAsync("member1", Arg.Any<CancellationToken>())
            .Returns(customerAccount);
        _hasher.Verify("bad", "uh").Returns(false);
        _hasher.Verify("good", "uh").Returns(true);

        var policySvc = Substitute.For<ISecurityPolicyService>();
        policySvc
            .GetEffectivePolicyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new EffectiveSecurityPolicyDto(
                    tenantId,
                    new PasswordPolicyDto(8, 128, false, false, false, false, null, 0, false),
                    new LockoutPolicyDto(MaxAttempts: 2, LockoutMinutes: 10),
                    new MfaPolicyDto(false),
                    new SessionPolicyDto(60, 7, 60, null),
                    new VerificationPolicyDto(15, 15, 3, 15, 5, 60)
                )
            );

        var tickets = Substitute.For<ITwoFactorPendingTicketService>();
        tickets
            .IssueForCustomerAccountAsync(
                customerAccount.Id,
                "customer_account:login",
                true,
                Arg.Any<CancellationToken>()
            )
            .Returns("user-2fa-ticket");

        var handler = new CustomerAccountLoginCommandHandler(
            _customerAccountRepo,
            _refreshRepo,
            _hasher,
            Substitute.For<IJwtService>(),
            _uow,
            Microsoft.Extensions.Options.Options.Create(new SecurityOptions()),
            _l,
            null,
            policySvc,
            tickets,
            _audit
        );

        var challenge = await handler.Handle(
            new CustomerAccountLoginCommand(
                "member1",
                "good",
                "iOS",
                "1.2.3.4",
                StaySignedIn: true
            ),
            CancellationToken.None
        );
        challenge.IsSuccess.Should().BeTrue();
        challenge.Value.Requires2FA.Should().BeTrue();
        challenge.Value.TwoFactorPendingToken.Should().Be("user-2fa-ticket");
        challenge.Value.StaySignedIn.Should().BeTrue();

        var fail1 = await handler.Handle(
            new CustomerAccountLoginCommand("member1", "bad", "iOS", "1.2.3.4"),
            CancellationToken.None
        );
        var fail2 = await handler.Handle(
            new CustomerAccountLoginCommand("member1", "bad", "iOS", "1.2.3.4"),
            CancellationToken.None
        );
        fail1.IsFailure.Should().BeTrue();
        fail2.IsFailure.Should().BeTrue();
        customerAccount.LockoutEnd.Should().NotBeNull();
        await _audit
            .Received()
            .LogLoginAttemptAsync(
                "member1",
                false,
                false,
                "Account locked",
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task StopImpersonation_ShouldReject_WhenImpersonatorOrTargetAccountRevoked()
    {
        var impersonatorId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var tokenCreated = new DateTime(2026, 11, 23, 10, 0, 0, DateTimeKind.Utc);
        var activeImpToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = targetId,
            ImpersonatorUserId = impersonatorId,
            Token = "imp-rt",
            CreatedAt = tokenCreated,
            ExpiresAt = DateTime.UtcNow.AddHours(4),
        };
        _currentUser.IsOperationalUser.Returns(true);
        _currentUser.Id.Returns(targetId);
        _refreshRepo
            .GetByTokenAsync("imp-rt", Arg.Any<CancellationToken>())
            .Returns(activeImpToken);

        var revCache = Substitute.For<IAccountRevocationCache>();
        revCache
            .IsTokenRevokedAsync(targetId, tokenCreated, Arg.Any<CancellationToken>())
            .Returns(false);
        revCache
            .IsTokenRevokedAsync(impersonatorId, tokenCreated, Arg.Any<CancellationToken>())
            .Returns(true);

        _l[Arg.Any<string>()].Returns(c => (string)c[0]);
        var handler = new Identity.Application.Commands.User.StopImpersonationCommandHandler(
            _userRepo,
            _refreshRepo,
            Substitute.For<IJwtService>(),
            _currentUser,
            Substitute.For<IUserSecurityService>(),
            Substitute.For<IUserPermissionCache>(),
            _uow,
            _audit,
            _l,
            null,
            revCache
        );

        var result = await handler.Handle(
            new Identity.Application.Commands.User.StopImpersonationCommand("imp-rt"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.SessionRevoked);
        await _userRepo
            .DidNotReceive()
            .GetWithRolesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void FormatAccountLockedMessage_ShouldRenderNumericMinutes_NeverLiteralPlaceholder()
    {
        var templateLocalizer = Substitute.For<ILocalizer>();
        templateLocalizer["auth.accountLocked", Arg.Any<object>()]
            .Returns(c =>
            {
                var args = c.ArgAt<object>(1);
                var mins = args.GetType().GetProperty("minutes")?.GetValue(args);
                return $"Account is locked. Please try again after {mins} minutes";
            });

        var tenMinMsg = AccountLockoutRecordingHelper.FormatAccountLockedMessage(
            templateLocalizer,
            DateTime.UtcNow.AddMinutes(9).AddSeconds(20)
        );
        tenMinMsg.Should().Contain("10 minutes");
        tenMinMsg.Should().NotContain("{minutes}");

        var legacyOnlyLocalizer = Substitute.For<ILocalizer>();
        legacyOnlyLocalizer["auth.accountLocked"]
            .Returns("Account is locked. Please try again after {minutes} minutes");
        var fallbackMsg = AccountLockoutRecordingHelper.FormatAccountLockedMessage(
            legacyOnlyLocalizer,
            DateTime.UtcNow.AddMinutes(4)
        );
        fallbackMsg.Should().Contain("4 minutes");
        fallbackMsg.Should().NotContain("{minutes}");
    }
}
