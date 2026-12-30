using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.Commands.Account;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.Auth;
using Identity.Application.Queries.Account;
using Identity.Domain.Entities;
using NSubstitute;

namespace Identity.Application.Tests.Account;

/// <summary>
/// Unit tests covering IP CIDR allowlists, Sudo step-up behavior, Emergency Account Lockdown,
/// and Personal Access Token issuance.
/// </summary>
public sealed class SovereignAccountWorldTests
{
    private readonly SovereignAccountTestContext _ctx = new();

    /// <summary>
    /// Verifies CIDR IP allowlist evaluation across permitted and blocked client addresses.
    /// </summary>
    [Theory]
    [InlineData("10.24.5.12", "[\"10.24.0.0/16\"]", true)]
    [InlineData("192.168.1.50", "[\"10.24.0.0/16\"]", false)]
    [InlineData("203.0.113.9", "[\"0.0.0.0/0\"]", true)]
    public async Task EvaluateIpAllowlist_ShouldEnforceCidrBlocksCorrectly(
        string clientIp,
        string allowedCidrsJson,
        bool expectedAllowed
    )
    {
        var userId = Guid.NewGuid();
        _ctx.SovereignRepo.GetSecurityProfileReadOnlyAsync(userId, Arg.Any<CancellationToken>())
            .Returns(
                new UserSecurityProfile
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    AllowedCidrsJson = allowedCidrsJson,
                }
            );

        var evaluator = new SovereignAccountSecurityEvaluator(_ctx.SovereignRepo);
        var (allowed, reason) = await evaluator.EvaluateIpAllowlistAsync(
            userId,
            clientIp,
            CancellationToken.None
        );

        Assert.Equal(expectedAllowed, allowed);
        if (!expectedAllowed)
        {
            Assert.NotNull(reason);
            Assert.Contains(clientIp, reason);
        }
    }

    /// <summary>
    /// Verifies Sudo-protected commands fail closed without real session-bound elevation (even when
    /// an arbitrary StepUpToken string is passed) and succeed once <see cref="ISudoService"/> validates.
    /// </summary>
    [Fact]
    public async Task SovereignAccountSecurityBehavior_ShouldBlockSudoProtectedCommand_WhenNotElevated()
    {
        var userId = Guid.NewGuid();
        _ctx.CurrentUser.Id.Returns(userId);
        _ctx.CurrentUser.IpAddress.Returns("127.0.0.1");

        _ctx.SudoService.ValidateCurrentSessionElevationAsync(
                userId,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new SudoValidationOutcome(
                    IsValid: false,
                    FailureCode: "Identity.SudoRequired",
                    FailureMessage: "Biometric/TOTP or cryptographic Sudo elevation is required.",
                    MethodUsed: null,
                    ExpiresAtUtc: null
                )
            );

        var evaluator = new SovereignAccountSecurityEvaluator(_ctx.SovereignRepo);
        var behavior = new SovereignAccountSecurityBehavior<StrictSudoTestCommand, Result>(
            _ctx.CurrentUser,
            evaluator,
            _ctx.SudoService
        );

        var cmd = new StrictSudoTestCommand(StepUpToken: "forged-or-non-empty-string");
        var blockedResult = await behavior.Handle(
            cmd,
            () => Task.FromResult(Result.Success()),
            CancellationToken.None
        );

        Assert.True(blockedResult.IsFailure);
        Assert.Equal("Identity.SudoRequired", blockedResult.Error.Code);

        _ctx.SudoService.ValidateCurrentSessionElevationAsync(
                userId,
                "valid-hmac-ticket",
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new SudoValidationOutcome(
                    IsValid: true,
                    FailureCode: null,
                    FailureMessage: null,
                    MethodUsed: "totp",
                    ExpiresAtUtc: DateTime.UtcNow.AddMinutes(15)
                )
            );

        var allowedResult = await behavior.Handle(
            new StrictSudoTestCommand(StepUpToken: "valid-hmac-ticket"),
            () => Task.FromResult(Result.Success()),
            CancellationToken.None
        );

        Assert.True(allowedResult.IsSuccess);
    }

    /// <summary>
    /// Verifies legacy ElevateSudo flag on UpdateAccountSecurity is rejected and Emergency Lockdown revokes sessions.
    /// </summary>
    [Fact]
    public async Task UpdateAccountSecurity_EmergencyLockdown_ShouldRequireMatchingConfirmationPhrase_AndRevokeAllSessions()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _ctx.CurrentUser.Id.Returns(userId);
        _ctx.CurrentUser.TenantId.Returns(tenantId);

        var user = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            TenantId = tenantId,
            Username = "seif.enterprise",
            Email = "seif@scripe.org",
            PasswordHash = "hash",
        };
        _ctx.UserRepo.GetByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        _ctx.SovereignRepo.GetOrCreateSecurityProfileAsync(
                userId,
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new UserSecurityProfile { Id = Guid.NewGuid(), UserId = userId });

        var handler = new UpdateAccountSecurityCommandHandler(
            _ctx.CurrentUser,
            _ctx.UserRepo,
            _ctx.RefreshTokenRepo,
            _ctx.SovereignRepo,
            _ctx.UnitOfWork,
            _ctx.AuditService,
            _ctx.Sender,
            _ctx.Localizer,
            _ctx.NotificationService
        );

        var downgradeAttempt = await handler.Handle(
            new UpdateAccountSecurityCommand(new UpdateAccountSecurityRequest(ElevateSudo: true)),
            CancellationToken.None
        );

        Assert.True(downgradeAttempt.IsFailure);
        Assert.Equal("Identity.SudoEndpointRequired", downgradeAttempt.Error.Code);

        var badResult = await handler.Handle(
            new UpdateAccountSecurityCommand(
                new UpdateAccountSecurityRequest(
                    TriggerEmergencyLockdown: true,
                    LockdownConfirmationPhrase: "wrong-phrase"
                )
            ),
            CancellationToken.None
        );

        Assert.True(badResult.IsFailure);
        await _ctx
            .RefreshTokenRepo.DidNotReceive()
            .RevokeAllForUserAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );

        _ctx.Sender.Send(Arg.Any<GetAccountSecurityQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new AccountSecurityDto(
                        90,
                        true,
                        8,
                        DateTime.UtcNow,
                        false,
                        89,
                        [],
                        false,
                        null,
                        ["0.0.0.0/0"],
                        "127.0.0.1",
                        true
                    )
                )
            );

        var validResult = await handler.Handle(
            new UpdateAccountSecurityCommand(
                new UpdateAccountSecurityRequest(
                    TriggerEmergencyLockdown: true,
                    LockdownConfirmationPhrase: "LOCKDOWN"
                )
            ),
            CancellationToken.None
        );

        Assert.True(validResult.IsSuccess);
        await _ctx
            .RefreshTokenRepo.Received(1)
            .RevokeAllForUserAsync(
                userId,
                Arg.Is<string>(s => s.Contains("Emergency Account Lockdown")),
                Arg.Any<CancellationToken>()
            );
        await _ctx
            .NotificationService.Received(1)
            .SendAsync(
                Arg.Is<string>(s => s.Contains("Emergency Account Lockdown")),
                Arg.Any<string>(),
                NotificationType.Error,
                NotificationTarget.User,
                userId,
                tenantId,
                NotificationCategory.Security,
                "/account/security",
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// Verifies Personal Access Token generation hashes secrets with SHA-256 and dispatches a security alert.
    /// </summary>
    [Fact]
    public async Task CreateAccountIntegrationItem_Pat_ShouldHashSecretWithSha256_AndTriggerSecurityNotification()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _ctx.CurrentUser.Id.Returns(userId);
        _ctx.CurrentUser.TenantId.Returns(tenantId);

        var permUsersView = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "users",
            Action = "view",
        };
        var permCrmRead = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "crm",
            Action = "read",
        };
        var role = new Role
        {
            Id = Guid.NewGuid(),
            NameEn = "Operator",
            NameAr = "مشغل",
            Code = "OPERATOR",
            RolePermissions =
            [
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    PermissionId = permUsersView.Id,
                    Permission = permUsersView,
                },
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    PermissionId = permCrmRead.Id,
                    Permission = permCrmRead,
                },
            ],
        };
        var user = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            TenantId = tenantId,
            Username = "pat.operator",
            Email = "pat@scripe.org",
            PasswordHash = "hash",
            UserRoles =
            [
                new UserRole
                {
                    UserId = userId,
                    RoleId = role.Id,
                    Role = role,
                    IsActive = true,
                },
            ],
        };
        _ctx.UserRepo.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        _ctx.PermissionRepo.GetFilteredAsync(null, null, Arg.Any<CancellationToken>())
            .Returns([permUsersView, permCrmRead]);
        _ctx.TenantPermissionRepo.GetPermissionIdsForTenantAsync(
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns([permUsersView.Id, permCrmRead.Id]);

        PersonalAccessToken? capturedPat = null;
        _ctx.SovereignRepo.AddPersonalAccessTokenAsync(
                Arg.Do<PersonalAccessToken>(p => capturedPat = p),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => ci.Arg<PersonalAccessToken>());

        var features = Substitute.For<IFeatureChecker, ITenantCredentialLimitSource>();
        features.IsEnabledAsync(tenantId, Arg.Any<string>(), default).Returns(true);
        ((ITenantCredentialLimitSource)features).GetCredentialLimitAsync(tenantId, default).Returns(-1);
        var locks = Substitute.For<IDistributedLock>();
        var lease = Substitute.For<IAsyncDisposable>();
        locks.AcquireAsync(default!, default, default, default).ReturnsForAnyArgs(lease);
        var handler = new CreateAccountIntegrationItemCommandHandler(
            _ctx.CurrentUser,
            _ctx.SovereignRepo,
            _ctx.UnitOfWork,
            _ctx.IdEncryption,
            _ctx.AuditService,
            _ctx.Localizer,
            _ctx.NotificationService,
            _ctx.UserRepo,
            _ctx.PermissionRepo,
            _ctx.TenantPermissionRepo,
            featureChecker: features,
            usage: new TenantCredentialUsage(_ctx.CurrentUser, locks: locks)
        );

        var cmd = new CreateAccountIntegrationItemCommand(
            new CreateAccountIntegrationItemRequest(
                ItemType: "PAT",
                Name: "Enterprise BI Sync CLI",
                Scopes: ["users.view", "crm.read"],
                ExpiresInDays: 90,
                AllowedCidrs: ["10.10.0.0/16"]
            )
        );

        var result = await handler.Handle(cmd, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(result.Value.OneTimePlaintextSecret));
        Assert.StartsWith("scr_pat_", result.Value.OneTimePlaintextSecret);
        Assert.NotNull(capturedPat);
        Assert.NotEqual(result.Value.OneTimePlaintextSecret, capturedPat!.TokenHash);
        Assert.Equal("[\"10.10.0.0/16\"]", capturedPat.AllowedCidrsJson);
        Assert.Equal(
            SovereignAccountSecurityEvaluator.HashSha256(result.Value.OneTimePlaintextSecret!),
            capturedPat.TokenHash
        );

        await _ctx
            .NotificationService.Received(1)
            .SendAsync(
                Arg.Is<string>(t => t.Contains("Personal Access Token")),
                Arg.Any<string>(),
                NotificationType.Warning,
                NotificationTarget.User,
                userId,
                Arg.Any<Guid?>(),
                NotificationCategory.Security,
                "/account/integrations",
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }
}
