using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Commands.CustomerAccount;
using Identity.Application.Commands.User;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Security unit tests covering Pair B deliverables: <see cref="ChangeUserPasswordCommandHandler"/>
/// in-place rotation and replay/lockout defense (<c>HIGH-07</c>), <see cref="ChangeCustomerAccountPasswordCommandHandler"/>
/// and <see cref="ForceCustomerAccountChangePasswordCommandHandler"/> parity, and mandatory MFA policy enforcement on
/// <see cref="Disable2FACommandHandler"/> and <see cref="DisableCustomerAccount2FACommandHandler"/> (<c>MED-05</c>).
/// </summary>
public sealed class ChangeUserPasswordAndUserAuthParityTests
{
    private readonly IUserRepository _userRepo = Substitute.For<IUserRepository>();
    private readonly ICustomerAccountRepository _customerAccountRepo =
        Substitute.For<ICustomerAccountRepository>();
    private readonly IRefreshTokenRepository _refreshRepo =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IIdentityUnitOfWork _uow = Substitute.For<IIdentityUnitOfWork>();
    private readonly IPasswordHasher _hasher = Substitute.For<IPasswordHasher>();
    private readonly ITfaService _tfa = Substitute.For<ITfaService>();
    private readonly IIdEncryptionService _idEnc = Substitute.For<IIdEncryptionService>();
    private readonly IDataScopeService _dataScope = Substitute.For<IDataScopeService>();
    private readonly IAuditService _audit = Substitute.For<IAuditService>();
    private readonly IAccountRevocationCache _revCache = Substitute.For<IAccountRevocationCache>();
    private readonly IAuditHubSubscriptionRegistry _hubSubs =
        Substitute.For<IAuditHubSubscriptionRegistry>();
    private readonly IEmailSender _email = Substitute.For<IEmailSender>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IPasswordMutationService _mutationSvc =
        Substitute.For<IPasswordMutationService>();
    private readonly ISessionIssuerService _sessionSvc = Substitute.For<ISessionIssuerService>();
    private readonly ISecurityPolicyService _policySvc = Substitute.For<ISecurityPolicyService>();

    private void SetupCommonDefaults()
    {
        _l[Arg.Any<string>(), Arg.Any<object[]>()].Returns(c => (string)c[0]);
        _l[Arg.Any<string>()].Returns(c => (string)c[0]);
        _uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(c =>
                c.ArgAt<Func<CancellationToken, Task<Result>>>(0)(c.ArgAt<CancellationToken>(1))
            );
        _dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((List<Guid>?)null);
        _policySvc
            .GetEffectivePolicyAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(
                new EffectiveSecurityPolicyDto(
                    null,
                    new PasswordPolicyDto(8, 128, true, false, true, false, null, 5, true),
                    new LockoutPolicyDto(3, 15),
                    new MfaPolicyDto(false),
                    new SessionPolicyDto(30, 7, 60, null),
                    new VerificationPolicyDto(10, 10, 3, 15, 5, 60)
                )
            );
    }

    private ChangeUserPasswordCommandHandler CreateUserChangeHandler() =>
        new(
            _userRepo,
            _idEnc,
            _hasher,
            _tfa,
            _uow,
            _dataScope,
            _audit,
            _refreshRepo,
            _revCache,
            _hubSubs,
            _email,
            NullLogger<ChangeUserPasswordCommandHandler>.Instance,
            _l,
            _currentUser,
            null,
            _mutationSvc,
            _sessionSvc,
            _policySvc
        );

    [Fact]
    public async Task ChangeUserPassword_ShouldRefuseImpersonation_BlockTotpReplay_AndRotateInPlace()
    {
        SetupCommonDefaults();
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _idEnc.TryDecrypt("enc-adm").Returns(userId);
        _currentUser.Id.Returns(userId);
        _currentUser.IsImpersonating.Returns(true);

        var impResult = await CreateUserChangeHandler()
            .Handle(
                new ChangeUserPasswordCommand(
                    "enc-adm",
                    "Old!1",
                    "NewStrong!2",
                    "111222",
                    "rt-old"
                ),
                CancellationToken.None
            );
        impResult.IsFailure.Should().BeTrue();
        impResult.Error.Code.Should().Be(ErrorCodes.ImpersonationWriteForbidden);

        _currentUser.IsImpersonating.Returns(false);
        var operationalUser = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            TenantId = tenantId,
            Username = "secadm",
            Email = "sec@t.test",
            PasswordHash = "old-h",
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "TOTP-SEC",
            LastTwoFactorCodeUsed = "REPLAY-HASH",
            LastTwoFactorCodeUsedAt = DateTime.UtcNow.AddSeconds(-10),
        };
        _userRepo.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(operationalUser);
        _hasher.Verify("Old!1", "old-h").Returns(true);
        _tfa.VerifyCode("TOTP-SEC", "111222").Returns(true);
        _tfa.HashCode("111222").Returns("REPLAY-HASH");

        var replayResult = await CreateUserChangeHandler()
            .Handle(
                new ChangeUserPasswordCommand(
                    "enc-adm",
                    "Old!1",
                    "NewStrong!2",
                    "111222",
                    "rt-old"
                ),
                CancellationToken.None
            );
        replayResult.IsFailure.Should().BeTrue();
        replayResult.Error.Code.Should().Be(ErrorCodes.TwoFactorCodeAlreadyUsed);

        _tfa.HashCode("111222").Returns("FRESH-HASH");
        _mutationSvc
            .ValidatePasswordCandidateAsync(
                PasswordPrincipalType.User,
                userId,
                "old-h",
                "NewStrong!2",
                tenantId,
                Arg.Any<PasswordValidationContext>(),
                true,
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());
        _mutationSvc
            .MutateUserPasswordAsync(
                operationalUser,
                "NewStrong!2",
                Arg.Any<PasswordMutationOptions>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new PasswordMutationOutcome(
                        userId,
                        PasswordPrincipalType.User,
                        DateTime.UtcNow,
                        null
                    )
                )
            );
        var cutoff = new DateTimeOffset(2026, 11, 23, 14, 0, 0, TimeSpan.Zero);
        _mutationSvc
            .PublishPasswordChangedSideEffectsAsync(
                PasswordPrincipalType.User,
                userId,
                "sec@t.test",
                Arg.Any<string>(),
                "secadm",
                PasswordMutationKind.SelfChange,
                true,
                true,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(cutoff);

        var currentRt = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Token = "rt-old",
            StaySignedIn = true,
            ExpiresAt = DateTime.UtcNow.AddDays(5),
        };
        _refreshRepo.GetByTokenAsync("rt-old", Arg.Any<CancellationToken>()).Returns(currentRt);
        _refreshRepo
            .TryRevokeAsync(currentRt.Id, Arg.Any<string>(), null, Arg.Any<CancellationToken>())
            .Returns(true);

        UserSessionIssueRequest? capturedSession = null;
        _sessionSvc
            .IssueUserSessionAsync(
                Arg.Do<UserSessionIssueRequest>(r => capturedSession = r),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new SessionIssueResult(
                        new TokenResponse(
                            "rot-jwt",
                            "rot-rt",
                            DateTime.UtcNow.AddMinutes(30),
                            StaySignedIn: true
                        ),
                        null,
                        null,
                        false
                    )
                )
            );

        var ok = await CreateUserChangeHandler()
            .Handle(
                new ChangeUserPasswordCommand(
                    "enc-adm",
                    "Old!1",
                    "NewStrong!2",
                    "111222",
                    "rt-old",
                    "Chrome",
                    "1.2.3.4"
                ),
                CancellationToken.None
            );

        ok.IsSuccess.Should().BeTrue();
        ok.Value.AccessToken.Should().Be("rot-jwt");
        ok.Value.RefreshToken.Should().Be("rot-rt");
        ok.Value.StaySignedIn.Should().BeTrue();
        await _refreshRepo
            .Received(1)
            .TryRevokeAsync(currentRt.Id, Arg.Any<string>(), null, Arg.Any<CancellationToken>());
        await _refreshRepo
            .Received(1)
            .RevokeAllForUserAsync(userId, Arg.Any<string>(), Arg.Any<CancellationToken>());
        _hubSubs.Received(1).RequestUserRevocation(userId);
        capturedSession.Should().NotBeNull();
        capturedSession!.IssuedAtUtc.Should().Be(cutoff.AddMilliseconds(5));
        capturedSession.StaySignedIn.Should().BeTrue();
    }

    [Fact]
    public async Task ChangeAndForceCustomerAccountPassword_ShouldEnforceLockoutAndRotateIntoMfaEnroll()
    {
        SetupCommonDefaults();
        var customerAccountId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var customerAccount = new CustomerAccount
        {
            Id = customerAccountId,
            TenantId = tenantId,
            Username = "usr",
            Email = "u@t.test",
            PasswordHash = "uh",
            IsActive = true,
            IsAccountActivated = true,
            MustChangePassword = true,
            Tenant = new Tenant { Id = tenantId, IsActive = true },
        };
        _currentUser.Id.Returns(customerAccountId);
        _customerAccountRepo
            .GetByIdTrackedWithTenantAsync(customerAccountId, Arg.Any<CancellationToken>())
            .Returns(customerAccount);
        _hasher.Verify("bad-pw", "uh").Returns(false);

        var changeHandler = new ChangeCustomerAccountPasswordCommandHandler(
            _currentUser,
            _customerAccountRepo,
            _hasher,
            _tfa,
            _refreshRepo,
            _uow,
            _mutationSvc,
            _sessionSvc,
            _policySvc,
            _audit,
            _l
        );

        var badPw = await changeHandler.Handle(
            new ChangeCustomerAccountPasswordCommand("bad-pw", "NewUsr!9"),
            CancellationToken.None
        );
        badPw.IsFailure.Should().BeTrue();
        badPw.Error.Code.Should().Be(ErrorCodes.PasswordIncorrect);
        customerAccount.FailedLoginAttempts.Should().Be(1);

        _hasher.Verify("NewUsr!9", "uh").Returns(false);
        _mutationSvc
            .ValidatePasswordCandidateAsync(
                PasswordPrincipalType.CustomerAccount,
                customerAccountId,
                "uh",
                "NewUsr!9",
                tenantId,
                Arg.Any<PasswordValidationContext>(),
                true,
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());
        _mutationSvc
            .MutateCustomerAccountPasswordAsync(
                customerAccount,
                "NewUsr!9",
                Arg.Any<PasswordMutationOptions>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new PasswordMutationOutcome(
                        customerAccountId,
                        PasswordPrincipalType.CustomerAccount,
                        DateTime.UtcNow,
                        null
                    )
                )
            );
        var revokedAt = new DateTimeOffset(2026, 11, 23, 14, 15, 0, TimeSpan.Zero);
        _mutationSvc
            .PublishPasswordChangedSideEffectsAsync(
                PasswordPrincipalType.CustomerAccount,
                customerAccountId,
                "u@t.test",
                Arg.Any<string>(),
                "usr",
                PasswordMutationKind.ForceChange,
                true,
                true,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(revokedAt);
        _sessionSvc
            .IssueCustomerAccountSessionAsync(
                Arg.Any<CustomerAccountSessionIssueRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new SessionIssueResult(
                        new TokenResponse(
                            "u-jwt",
                            "u-rt",
                            DateTime.UtcNow.AddMinutes(30),
                            RequireMfaEnrollment: true
                        ),
                        null,
                        null,
                        false
                    )
                )
            );

        var forceHandler = new ForceCustomerAccountChangePasswordCommandHandler(
            _currentUser,
            _customerAccountRepo,
            _hasher,
            _refreshRepo,
            _uow,
            _mutationSvc,
            _sessionSvc,
            _l
        );

        var forceOk = await forceHandler.Handle(
            new ForceCustomerAccountChangePasswordCommand("NewUsr!9", "NewUsr!9"),
            CancellationToken.None
        );
        forceOk.IsSuccess.Should().BeTrue();
        forceOk.Value.RequireMfaEnrollment.Should().BeTrue();
        await _mutationSvc
            .Received(1)
            .PublishPasswordChangedSideEffectsAsync(
                PasswordPrincipalType.CustomerAccount,
                customerAccountId,
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                PasswordMutationKind.ForceChange,
                true,
                true,
                Arg.Is<string>(json =>
                    CustomerAccountAuditDetails.Identifies(json, customerAccountId)
                ),
                Arg.Any<CancellationToken>()
            );
        await _sessionSvc
            .Received(1)
            .IssueCustomerAccountSessionAsync(
                Arg.Is<CustomerAccountSessionIssueRequest>(r =>
                    r.ForceMustChangePasswordFalse && r.IssuedAtUtc == revokedAt.AddMilliseconds(5)
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task DisableUserAndCustomerAccount2FA_ShouldBlockWhenMfaPolicyRequired_AndRevokeSessionsOnSuccess()
    {
        SetupCommonDefaults();
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var operationalUser = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            TenantId = null,
            Username = "a2fa",
            PasswordHash = "ah",
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "S1",
        };
        var passkeyRepo = Substitute.For<IUserPasskeyRepository>();
        passkeyRepo.GetByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns([]);
        var multiTenantUser = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            TenantId = null,
            Username = "a2fa",
            PasswordHash = "ah",
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "S1",
            UserRoles =
            [
                new UserRole
                {
                    UserId = userId,
                    TenantId = tenantId,
                    RoleId = Guid.NewGuid(),
                },
            ],
        };
        _currentUser.Id.Returns(userId);
        _currentUser.IsImpersonating.Returns(false);
        _userRepo.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(multiTenantUser);
        _userRepo
            .GetByIdTrackedIgnoreFiltersAsync(userId, Arg.Any<CancellationToken>())
            .Returns(operationalUser);
        _hasher.Verify("pw", "ah").Returns(true);
        _tfa.VerifyCode("S1", "123456").Returns(true);
        _tfa.HashCode("123456").Returns("H-123456");

        _policySvc
            .GetEffectivePolicyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new EffectiveSecurityPolicyDto(
                    tenantId,
                    new PasswordPolicyDto(8, 128, false, false, false, false, null, 0, false),
                    new LockoutPolicyDto(5, 15),
                    new MfaPolicyDto(Require2FA: true),
                    new SessionPolicyDto(30, 7, 60, null),
                    new VerificationPolicyDto(10, 10, 3, 15, 5, 60)
                )
            );

        var userDisable = new Disable2FACommandHandler(
            _userRepo,
            _hasher,
            _tfa,
            _uow,
            _audit,
            _l,
            null,
            null,
            _currentUser,
            _policySvc,
            passkeyRepo,
            _refreshRepo,
            _revCache,
            _hubSubs
        );

        var blocked = await userDisable.Handle(
            new Disable2FACommand(userId, "pw", "123456"),
            CancellationToken.None
        );
        blocked.IsFailure.Should().BeTrue();
        blocked.Error.Code.Should().Be(ErrorCodes.MfaEnrollmentRequired);

        _currentUser.Id.Returns(Guid.NewGuid());
        var crossUser = await userDisable.Handle(
            new Disable2FACommand(userId, "pw", "123456"),
            CancellationToken.None
        );
        crossUser.IsFailure.Should().BeTrue();
        crossUser.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var customerAccountId = Guid.NewGuid();
        var customerAccount = new CustomerAccount
        {
            Id = customerAccountId,
            TenantId = tenantId,
            Username = "u2fa",
            PasswordHash = "uh",
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "S2",
        };
        _currentUser.Id.Returns(customerAccountId);
        _currentUser.IsImpersonating.Returns(false);
        _customerAccountRepo
            .GetByIdTrackedWithTenantAsync(customerAccountId, Arg.Any<CancellationToken>())
            .Returns(customerAccount);
        _hasher.Verify("upw", "uh").Returns(true);

        var failClosedDisable = new DisableCustomerAccount2FACommandHandler(
            _customerAccountRepo,
            _hasher,
            _uow,
            _currentUser,
            _dataScope,
            _l,
            null,
            tfaService: null
        );
        var failClosed = await failClosedDisable.Handle(
            new DisableCustomerAccount2FACommand(customerAccountId, "upw", null),
            CancellationToken.None
        );
        failClosed.IsFailure.Should().BeTrue();
        customerAccount.IsTwoFactorEnabled.Should().BeTrue();

        var customerAccountDisable = new DisableCustomerAccount2FACommandHandler(
            _customerAccountRepo,
            _hasher,
            _uow,
            _currentUser,
            _dataScope,
            _l,
            null,
            _tfa,
            _audit,
            _refreshRepo,
            _revCache,
            _policySvc
        );

        _currentUser.Id.Returns(Guid.NewGuid());
        var crossCustomerAccount = await customerAccountDisable.Handle(
            new DisableCustomerAccount2FACommand(customerAccountId, "upw", "654321"),
            CancellationToken.None
        );
        crossCustomerAccount.IsFailure.Should().BeTrue();
        crossCustomerAccount.Error.Code.Should().Be(ErrorCodes.Forbidden);
        _currentUser.Id.Returns(customerAccountId);

        var customerAccountBlocked = await customerAccountDisable.Handle(
            new DisableCustomerAccount2FACommand(customerAccountId, "upw", "654321"),
            CancellationToken.None
        );
        customerAccountBlocked.IsFailure.Should().BeTrue();
        customerAccountBlocked.Error.Code.Should().Be(ErrorCodes.MfaEnrollmentRequired);

        _policySvc
            .GetEffectivePolicyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new EffectiveSecurityPolicyDto(
                    tenantId,
                    new PasswordPolicyDto(8, 128, false, false, false, false, null, 0, false),
                    new LockoutPolicyDto(5, 15),
                    new MfaPolicyDto(Require2FA: false),
                    new SessionPolicyDto(30, 7, 60, null),
                    new VerificationPolicyDto(10, 10, 3, 15, 5, 60)
                )
            );

        customerAccount.IsAccountActivated = false;
        var unactivated = await customerAccountDisable.Handle(
            new DisableCustomerAccount2FACommand(customerAccountId, "upw", "654321"),
            CancellationToken.None
        );
        unactivated.IsFailure.Should().BeTrue();
        unactivated.Error.Code.Should().Be(ErrorCodes.NotFound);
        customerAccount.IsAccountActivated = true;

        var missingCode = await customerAccountDisable.Handle(
            new DisableCustomerAccount2FACommand(customerAccountId, "upw", null),
            CancellationToken.None
        );
        missingCode.IsFailure.Should().BeTrue();
        missingCode.Error.Code.Should().Be(ErrorCodes.TwoFactorCodeRequired);

        _tfa.VerifyCode("S2", "654321").Returns(true);
        _tfa.HashCode("654321").Returns("H-654321");
        var customerAccountDisabled = await customerAccountDisable.Handle(
            new DisableCustomerAccount2FACommand(customerAccountId, "upw", "654321"),
            CancellationToken.None
        );
        customerAccountDisabled.IsSuccess.Should().BeTrue();
        customerAccount.IsTwoFactorEnabled.Should().BeFalse();
        await _refreshRepo
            .Received(1)
            .RevokeAllForCustomerAccountAsync(
                customerAccountId,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
        await _revCache
            .Received(1)
            .MarkRevokedAsync(customerAccountId, Arg.Any<CancellationToken>());
        await _audit
            .Received(1)
            .LogSecurityEventAsync(
                AuditEventTypes.TwoFactorDisabled,
                Arg.Is<string>(json =>
                    CustomerAccountAuditDetails.Identifies(json, customerAccountId)
                ),
                Arg.Any<CancellationToken>()
            );
    }
}
