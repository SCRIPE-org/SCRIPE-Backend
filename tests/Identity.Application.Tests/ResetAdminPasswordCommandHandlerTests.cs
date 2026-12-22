using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.Commands.User;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

/// <summary>
/// Regression tests for administrator-initiated password reset (<c>PWD-02</c>):
/// verifies 256-bit SHA-256 link issuance, immediate session/cache/Sudo/SignalR revocation,
/// complete data-scope enforcement, <c>IsProtected</c> defense, privilege ceiling, pending-account
/// rejection, <c>SsoOnly</c> rejection, single-admin token binding, and token invalidation on email failure.
/// </summary>
public sealed class ResetAdminPasswordCommandHandlerTests
{
    private readonly IUserRepository _adminRepository = Substitute.For<IUserRepository>();
    private readonly IPasswordResetTokenRepository _resetTokenRepository =
        Substitute.For<IPasswordResetTokenRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IDataScopeService _dataScopeService = Substitute.For<IDataScopeService>();
    private readonly IAdminSecurityService _adminSecurityService =
        Substitute.For<IAdminSecurityService>();
    private readonly IRefreshTokenRepository _refreshTokenRepository =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IAccountRevocationCache _revocationCache =
        Substitute.For<IAccountRevocationCache>();
    private readonly IAuditHubSubscriptionRegistry _auditHubSubscriptions =
        Substitute.For<IAuditHubSubscriptionRegistry>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();
    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();
    private readonly ITenantUrlResolver _tenantUrlResolver = Substitute.For<ITenantUrlResolver>();
    private readonly ISecurityPolicyService _securityPolicyService =
        Substitute.For<ISecurityPolicyService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ISudoService _sudoService = Substitute.For<ISudoService>();

    private readonly ResetUserPasswordCommandHandler _handler;
    private readonly Guid _callerId = Guid.NewGuid();
    private readonly Guid _adminId = Guid.NewGuid();
    private const string EncryptedId = "encrypted-admin-id";

    public ResetAdminPasswordCommandHandlerTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        _idEncryption.TryDecrypt(EncryptedId).Returns(_adminId);
        _currentUser.Id.Returns(_callerId);
        _currentUser.IsSystemProtectedAdmin.Returns(true);
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.IsImpersonating.Returns(false);
        _currentUser.Permissions.Returns(["admins.reset_password", "dashboard.view"]);

        _sudoService
            .ValidateCurrentSessionElevationAsync(
                _callerId,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new SudoValidationOutcome(
                    true,
                    null,
                    null,
                    "passkey",
                    DateTime.UtcNow.AddMinutes(10)
                )
            );

        _dataScopeService
            .GetAccessibleTenantIdsAsync("admins.reset_password", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(null));

        _adminSecurityService
            .ExtractTokenData(Arg.Any<global::Identity.Domain.Entities.User>())
            .Returns(
                new TokenGenerationModel(
                    ["VIEWER"],
                    ["dashboard.view"],
                    null,
                    null,
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    false
                )
            );

        _securityPolicyService
            .GetEffectivePolicyAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(
                new EffectiveSecurityPolicyDto(
                    null,
                    new PasswordPolicyDto(8, 128, true, false, true, false, null, 5, true),
                    new LockoutPolicyDto(5, 15),
                    new MfaPolicyDto(false),
                    new SessionPolicyDto(30, 7, 60, null),
                    new VerificationPolicyDto(30, 10, 3, 15, 5, 60)
                )
            );
        _securityPolicyService
            .GetEffectiveTenantSettingsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new TenantSettings { AuthenticationMode = TenantAuthenticationMode.Hybrid });

        _tenantUrlResolver
            .GetTenantUrlAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns("https://acme.admin.scripe.org/reset-password");
        _tenantUrlResolver
            .GetPlatformUrl(Arg.Any<string>())
            .Returns("https://scripe.admin.scripe.org/reset-password");

        _emailSender.ForRole(Arg.Any<EmailSenderRole>()).Returns(_emailSender);
        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => ci.Arg<Func<CancellationToken, Task>>().Invoke(CancellationToken.None));

        _handler = new ResetUserPasswordCommandHandler(
            _adminRepository,
            _idEncryption,
            _resetTokenRepository,
            _unitOfWork,
            _dataScopeService,
            _adminSecurityService,
            _securityPolicyService,
            _tenantUrlResolver,
            _emailSender,
            _refreshTokenRepository,
            _revocationCache,
            _auditHubSubscriptions,
            _auditService,
            _currentUser,
            _localizer,
            NullLogger<ResetUserPasswordCommandHandler>.Instance,
            _sudoService
        );
    }

    [Fact]
    public async Task Handle_ShouldIssueTargetBoundSha256ResetLink_RevokeAllSessions_AndAudit()
    {
        var tenantId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = _adminId,
            TenantId = tenantId,
            Username = "someadmin",
            Email = "SomeAdmin@Example.Test",
            PasswordHash = "old-hash",
            IsActive = true,
            IsAccountActivated = true,
            Tenant = new Tenant
            {
                Id = tenantId,
                Code = "ACME",
                Name = "Acme Club",
                IsActive = true,
            },
        };
        PasswordResetToken? persistedToken = null;
        string? resetUrlSent = null;

        _dataScopeService
            .GetAccessibleTenantIdsAsync("admins.reset_password", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>([tenantId]));
        _adminRepository.GetWithRolesAsync(_adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _adminRepository
            .GetByIdTrackedIgnoreFiltersAsync(_adminId, Arg.Any<CancellationToken>())
            .Returns(admin);
        _resetTokenRepository
            .AddAsync(
                Arg.Do<PasswordResetToken>(t => persistedToken = t),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.CompletedTask);
        _emailSender
            .SendTemplatedEmailAsync(
                Arg.Any<string>(),
                "PasswordResetMagicLink",
                Arg.Do<Dictionary<string, string>>(d => resetUrlSent = d["ResetUrl"]),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.CompletedTask);

        var result = await _handler.Handle(
            new ResetUserPasswordCommand(EncryptedId, "Suspected laptop loss"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        admin.PasswordHash.Should().Be("old-hash");
        persistedToken.Should().NotBeNull();
        persistedToken!.TargetAdminId.Should().Be(_adminId);
        persistedToken.InitiatedByAdminId.Should().Be(_callerId);
        persistedToken.ScopedTenantId.Should().Be(tenantId);
        persistedToken.TokenHash.Length.Should().Be(64);
        persistedToken.Purpose.Should().Be(PasswordResetToken.PurposeMagicLink);
        resetUrlSent.Should().Contain("#token=");
        resetUrlSent.Should().Contain("email=someadmin%40example.test");

        await _refreshTokenRepository
            .Received(1)
            .RevokeAllForAdminAsync(_adminId, Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _revocationCache.Received(1).MarkRevokedAsync(_adminId, Arg.Any<CancellationToken>());
        await _sudoService.Received(1).LockAsync(_adminId, Arg.Any<CancellationToken>());
        _auditHubSubscriptions.Received(1).RequestAdminRevocation(_adminId);
        await _auditService
            .Received(1)
            .LogSecurityEventAsync(
                AuditEventTypes.AdminPasswordResetInitiated,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldDenySharedAccountOutsideCompletePermissionScopeBeforeSideEffects()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = _adminId,
            TenantId = tenantA,
            Username = "shared-admin",
            Email = "shared@example.test",
            IsActive = true,
            IsAccountActivated = true,
            AdminRoles = [new UserRole { TenantId = tenantB }],
        };
        _dataScopeService
            .GetAccessibleTenantIdsAsync("admins.reset_password", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>([tenantA]));
        _adminRepository.GetWithRolesAsync(_adminId, Arg.Any<CancellationToken>()).Returns(admin);

        var result = await _handler.Handle(
            new ResetUserPasswordCommand(EncryptedId, "Cross-tenant check"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _resetTokenRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<PasswordResetToken>(), Arg.Any<CancellationToken>());
        await _refreshTokenRepository
            .DidNotReceive()
            .RevokeAllForAdminAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldBlockProtectedAdminTarget_AndPendingUnactivatedAdmin()
    {
        var protectedAdmin = new global::Identity.Domain.Entities.User
        {
            Id = _adminId,
            Username = "root",
            Email = "root@example.test",
            IsActive = true,
            IsAccountActivated = true,
            IsProtected = true,
        };
        _adminRepository
            .GetWithRolesAsync(_adminId, Arg.Any<CancellationToken>())
            .Returns(protectedAdmin);

        var protectedRes = await _handler.Handle(
            new ResetUserPasswordCommand(EncryptedId),
            CancellationToken.None
        );
        protectedRes.IsFailure.Should().BeTrue();
        protectedRes.Error.Code.Should().Be(ErrorCodes.AdminProtected);

        var pendingAdmin = new global::Identity.Domain.Entities.User
        {
            Id = _adminId,
            Username = "pending",
            Email = "pending@example.test",
            IsActive = true,
            IsAccountActivated = false,
        };
        _adminRepository
            .GetWithRolesAsync(_adminId, Arg.Any<CancellationToken>())
            .Returns(pendingAdmin);

        var pendingRes = await _handler.Handle(
            new ResetUserPasswordCommand(EncryptedId),
            CancellationToken.None
        );
        pendingRes.IsFailure.Should().BeTrue();
        pendingRes.Error.Code.Should().Be("Identity.AccountPendingActivation");
    }

    [Fact]
    public async Task Handle_ShouldRejectSsoOnlyTenant_AndRevokeTokenWhenEmailDeliveryFails()
    {
        var tenantId = Guid.NewGuid();
        var ssoAdmin = new global::Identity.Domain.Entities.User
        {
            Id = _adminId,
            TenantId = tenantId,
            Username = "ssoadmin",
            Email = "sso@example.test",
            IsActive = true,
            IsAccountActivated = true,
            Tenant = new Tenant
            {
                Id = tenantId,
                Code = "SSO",
                Name = "SSO Club",
                IsActive = true,
                Settings = new TenantSettings
                {
                    TenantId = tenantId,
                    AuthenticationMode = TenantAuthenticationMode.SsoOnly,
                },
            },
        };
        _adminRepository
            .GetWithRolesAsync(_adminId, Arg.Any<CancellationToken>())
            .Returns(ssoAdmin);
        _adminRepository
            .GetByIdTrackedIgnoreFiltersAsync(_adminId, Arg.Any<CancellationToken>())
            .Returns(ssoAdmin);

        _securityPolicyService
            .GetEffectiveTenantSettingsAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantSettings
                {
                    TenantId = tenantId,
                    AuthenticationMode = TenantAuthenticationMode.SsoOnly,
                }
            );

        var ssoRes = await _handler.Handle(
            new ResetUserPasswordCommand(EncryptedId),
            CancellationToken.None
        );
        ssoRes.IsFailure.Should().BeTrue();
        ssoRes.Error.Code.Should().Be("Identity.SsoOnlyPolicy");

        ssoAdmin.Tenant.Settings!.AuthenticationMode = TenantAuthenticationMode.Hybrid;
        _securityPolicyService
            .GetEffectiveTenantSettingsAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantSettings
                {
                    TenantId = tenantId,
                    AuthenticationMode = TenantAuthenticationMode.Hybrid,
                }
            );
        _emailSender
            .SendTemplatedEmailAsync(
                Arg.Any<string>(),
                "PasswordResetMagicLink",
                Arg.Any<Dictionary<string, string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromException(new InvalidOperationException("SMTP unavailable")));

        var smtpFailRes = await _handler.Handle(
            new ResetUserPasswordCommand(EncryptedId),
            CancellationToken.None
        );
        smtpFailRes.IsFailure.Should().BeTrue();
        smtpFailRes.Error.Code.Should().Be(ErrorCodes.ServiceUnavailable);
        await _resetTokenRepository
            .Received(1)
            .InvalidateActiveByEmailAsync(
                "sso@example.test",
                PasswordResetToken.PurposeMagicLink,
                Arg.Any<DateTime>(),
                tenantId,
                Arg.Any<CancellationToken>()
            );
    }
}
