using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.Commands.Account;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.Admin;
using Identity.Application.Queries.Account;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Account;

/// <summary>
/// Unit tests for the Clean 9-Page B2B Enterprise Account Console (v4.0):
/// 1. IP CIDR Allowlist & 15-Minute Biometric Sudo Elevation
/// 2. Emergency Account Lockdown (requiring exact username or 'LOCKDOWN')
/// 3. Personal Profile Dossier & Dynamic Custom Fields ("identity.admin")
/// 4. Platform Sovereign vs. Tenant Plan/Quotas & 3-State Capabilities Matrix
/// 5. SHA-256 Personal Access Token (PAT) Generation & Security Notification Dispatch
/// 6. Live Notification Matrix Persistence & 1-Click Test Alert Dispatch
/// </summary>
public sealed class SovereignAccountWorldTests
{
    private readonly ISovereignAccountRepository _sovereignRepo =
        Substitute.For<ISovereignAccountRepository>();
    private readonly IAdminRepository _adminRepo = Substitute.For<IAdminRepository>();
    private readonly IRefreshTokenRepository _refreshTokenRepo =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ISender _sender = Substitute.For<ISender>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly INotificationService _notificationService =
        Substitute.For<INotificationService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly IMemoryCache _cache = new MemoryCache(new MemoryCacheOptions());

    public SovereignAccountWorldTests()
    {
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc_{ci.Arg<Guid>():N}");
        _idEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var input = ci.ArgAt<string>(0);
                if (
                    input.StartsWith("enc_", StringComparison.Ordinal)
                    && Guid.TryParseExact(input[4..], "N", out var g)
                )
                {
                    return (Guid?)g;
                }
                if (Guid.TryParse(input, out var raw))
                {
                    return (Guid?)raw;
                }
                return null;
            });

        _mapper
            .Map<AdminResponse>(Arg.Any<Admin>())
            .Returns(ci =>
            {
                var a = ci.Arg<Admin>();
                return new AdminResponse(
                    $"enc_{a.Id:N}",
                    a.Username,
                    a.FirstName,
                    a.LastName,
                    a.PhoneNumber,
                    a.Email,
                    a.ProfileImageUrl,
                    a.IsActive,
                    a.LastLoginAt,
                    a.CreatedAt,
                    a.ModifiedAt,
                    a.Notes,
                    [],
                    [],
                    a.TenantId.HasValue ? $"enc_{a.TenantId.Value:N}" : null,
                    a.Tenant?.Name,
                    a.IsSuperAdmin,
                    a.IsProtected,
                    a.IsAccountActivated,
                    a.MustChangePassword
                );
            });
    }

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
        // Arrange
        var adminId = Guid.NewGuid();
        _sovereignRepo
            .GetSecurityProfileReadOnlyAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(
                new AdminSecurityProfile
                {
                    Id = Guid.NewGuid(),
                    AdminId = adminId,
                    AllowedCidrsJson = allowedCidrsJson,
                }
            );

        var evaluator = new SovereignAccountSecurityEvaluator(_sovereignRepo, _cache);

        // Act
        var (allowed, reason) = await evaluator.EvaluateIpAllowlistAsync(
            adminId,
            clientIp,
            CancellationToken.None
        );

        // Assert
        Assert.Equal(expectedAllowed, allowed);
        if (!expectedAllowed)
        {
            Assert.NotNull(reason);
            Assert.Contains(clientIp, reason);
        }
    }

    [Fact]
    public async Task SovereignAccountSecurityBehavior_ShouldBlockSudoProtectedCommand_WhenNotElevated()
    {
        // Arrange
        var adminId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);
        _currentUser.IpAddress.Returns("127.0.0.1");

        var evaluator = new SovereignAccountSecurityEvaluator(_sovereignRepo, _cache);
        var behavior = new SovereignAccountSecurityBehavior<StrictSudoTestCommand, Result>(
            _currentUser,
            evaluator
        );

        var cmd = new StrictSudoTestCommand(StepUpToken: null);

        // Act
        var blockedResult = await behavior.Handle(
            cmd,
            () => Task.FromResult(Result.Success()),
            CancellationToken.None
        );

        // Assert — blocked before elevation
        Assert.True(blockedResult.IsFailure);
        Assert.Equal("Identity.SudoRequired", blockedResult.Error.Code);

        // Act 2 — grant 15-min Sudo elevation and retry
        evaluator.GrantSudoElevation(adminId);
        var allowedResult = await behavior.Handle(
            cmd,
            () => Task.FromResult(Result.Success()),
            CancellationToken.None
        );

        // Assert
        Assert.True(allowedResult.IsSuccess);
    }

    [Fact]
    public async Task UpdateAccountSecurity_EmergencyLockdown_ShouldRequireMatchingConfirmationPhrase_AndRevokeAllSessions()
    {
        // Arrange
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);
        _currentUser.TenantId.Returns(tenantId);

        var admin = new Admin
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "seif.enterprise",
            Email = "seif@scripe.org",
            PasswordHash = "hash",
        };
        _adminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _sovereignRepo
            .GetOrCreateSecurityProfileAsync(
                adminId,
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new AdminSecurityProfile { Id = Guid.NewGuid(), AdminId = adminId });

        var evaluator = new SovereignAccountSecurityEvaluator(_sovereignRepo, _cache);
        var handler = new UpdateAccountSecurityCommandHandler(
            _currentUser,
            _adminRepo,
            _refreshTokenRepo,
            _sovereignRepo,
            evaluator,
            _unitOfWork,
            _auditService,
            _sender,
            _localizer,
            _notificationService
        );

        // Act 1 — invalid phrase should fail validation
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
        await _refreshTokenRepo
            .DidNotReceive()
            .RevokeAllForAdminAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );

        // Act 2 — typing exact 'LOCKDOWN' revokes all sessions and sends Security alert
        _sender
            .Send(Arg.Any<GetAccountSecurityQuery>(), Arg.Any<CancellationToken>())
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
        await _refreshTokenRepo
            .Received(1)
            .RevokeAllForAdminAsync(
                adminId,
                Arg.Is<string>(s => s.Contains("Emergency Account Lockdown")),
                Arg.Any<CancellationToken>()
            );
        await _notificationService
            .Received(1)
            .SendAsync(
                Arg.Is<string>(s => s.Contains("Emergency Account Lockdown")),
                Arg.Any<string>(),
                NotificationType.Error,
                NotificationTarget.User,
                adminId,
                tenantId,
                NotificationCategory.Security,
                "/account/security",
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task CreateAccountIntegrationItem_Pat_ShouldHashSecretWithSha256_AndTriggerSecurityNotification()
    {
        // Arrange
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);
        _currentUser.TenantId.Returns(tenantId);

        PersonalAccessToken? capturedPat = null;
        _sovereignRepo
            .AddPersonalAccessTokenAsync(
                Arg.Do<PersonalAccessToken>(p => capturedPat = p),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => ci.Arg<PersonalAccessToken>());

        var handler = new CreateAccountIntegrationItemCommandHandler(
            _currentUser,
            _sovereignRepo,
            _unitOfWork,
            _idEncryption,
            _auditService,
            _localizer,
            _notificationService
        );

        var cmd = new CreateAccountIntegrationItemCommand(
            new CreateAccountIntegrationItemRequest(
                ItemType: "PAT",
                Name: "Enterprise BI Sync CLI",
                Scopes: ["identity:read", "crm:read"],
                ExpiresInDays: 90
            )
        );

        // Act
        var result = await handler.Handle(cmd, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(result.Value.OneTimePlaintextSecret));
        Assert.StartsWith("scr_pat_", result.Value.OneTimePlaintextSecret);

        Assert.NotNull(capturedPat);
        Assert.NotEqual(result.Value.OneTimePlaintextSecret, capturedPat!.TokenHash);
        Assert.Equal(
            SovereignAccountSecurityEvaluator.HashSha256(result.Value.OneTimePlaintextSecret!),
            capturedPat.TokenHash
        );

        await _notificationService
            .Received(1)
            .SendAsync(
                Arg.Is<string>(t => t.Contains("Personal Access Token")),
                Arg.Any<string>(),
                NotificationType.Warning,
                NotificationTarget.User,
                adminId,
                Arg.Any<Guid?>(),
                NotificationCategory.Security,
                "/account/integrations",
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetAccountDossier_And_UpdateMyProfile_ShouldReadAndSaveDynamicCustomFields()
    {
        // Arrange
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);

        var admin = new Admin
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "admin.ahly",
            Email = "admin@ahly.com",
            FirstName = "Mahmoud",
            LastName = "El-Khatib",
            PasswordHash = "hash",
            IsAccountActivated = true,
        };
        _adminRepo
            .GetWithRolesAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(admin);
        _adminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _sovereignRepo
            .GetOrCreatePreferenceAsync(adminId, tenantId, Arg.Any<CancellationToken>())
            .Returns(new AdminPreference { Id = Guid.NewGuid(), AdminId = adminId });
        _sovereignRepo
            .GetClubMembershipsAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<AdminClubMembershipReadModel>());

        var customFieldService = Substitute.For<ISetupAccountCustomFieldService>();
        customFieldService
            .GetFieldsForSetupAsync("identity.admin", adminId, tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new List<SetupCustomFieldDto>
                {
                    new(
                        "executive_department",
                        "Executive Department",
                        "الإدارة التنفيذية",
                        null,
                        null,
                        "text",
                        false,
                        0,
                        null,
                        null,
                        1,
                        "Commercial Operations"
                    ),
                }
            );
        customFieldService
            .SaveFieldsFromSetupAsync(
                "identity.admin",
                adminId,
                tenantId,
                Arg.Any<IReadOnlyDictionary<string, object?>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());

        var queryHandler = new GetAccountDossierQueryHandler(
            _currentUser,
            _adminRepo,
            _sovereignRepo,
            _idEncryption,
            _mapper,
            _localizer,
            customFieldService
        );

        // Act 1 — Query Dossier
        var dossierResult = await queryHandler.Handle(
            new GetAccountDossierQuery(),
            CancellationToken.None
        );

        // Assert 1
        Assert.True(dossierResult.IsSuccess);
        Assert.True(dossierResult.Value.IsEmailVerified);
        Assert.Contains(dossierResult.Value.CustomFields, f => f.Key == "executive_department");

        // Act 2 — Update Profile with CustomFields
        var updateHandler = new UpdateMyProfileCommandHandler(
            _adminRepo,
            _unitOfWork,
            _auditService,
            _localizer,
            _cache,
            customFieldService
        );
        var updateResult = await updateHandler.Handle(
            new UpdateMyProfileCommand(
                adminId,
                FirstName: "Mahmoud",
                LastName: "El-Khatib",
                PhoneNumber: "+201000000001",
                CustomFields: new Dictionary<string, object?>
                {
                    ["executive_department"] = "Executive Board & Strategy",
                }
            ),
            CancellationToken.None
        );

        // Assert 2
        Assert.True(updateResult.IsSuccess);
        await customFieldService
            .Received(1)
            .SaveFieldsFromSetupAsync(
                "identity.admin",
                adminId,
                tenantId,
                Arg.Is<IReadOnlyDictionary<string, object?>>(d =>
                    d.ContainsKey("executive_department")
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetAccountPlan_ShouldAdaptBetweenPlatformSovereignAndTenantAdmin()
    {
        // Arrange
        var adminId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);

        var platformAdmin = new Admin
        {
            Id = adminId,
            TenantId = null,
            IsSuperAdmin = true,
            Username = "superadmin",
            Email = "root@scripe.org",
            PasswordHash = "hash",
        };

        _adminRepo
            .GetWithRolesAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(platformAdmin);
        _sovereignRepo
            .GetOrCreateSecurityProfileAsync(
                adminId,
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new AdminSecurityProfile
                {
                    Id = Guid.NewGuid(),
                    AdminId = adminId,
                    SupportVerificationPin = "991-204",
                }
            );
        _sovereignRepo
            .GetResourceUsageCountsAsync(adminId, Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new TenantResourceUsageCounts(4, 6, 3, 2));

        var handler = new GetAccountPlanQueryHandler(
            _currentUser,
            _adminRepo,
            _sovereignRepo,
            _unitOfWork,
            _mapper,
            _localizer
        );

        // Act
        var result = await handler.Handle(new GetAccountPlanQuery(), CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.Value.IsPlatformSovereign);
        Assert.Equal(
            "Platform Sovereign Tier — Unrestricted System Access",
            result.Value.EditionDisplayName
        );
        Assert.Contains(result.Value.Quotas, q => q.QuotaCode == "Identity.MaxAdmins" && q.IsUnlimited);
    }

    public sealed record StrictSudoTestCommand(string? StepUpToken)
        : ICommand,
            ISovereignSudoProtectedCommand
    {
        public bool EnforceStrictStepUp => true;
    }
}
