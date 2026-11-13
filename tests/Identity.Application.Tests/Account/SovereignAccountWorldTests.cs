using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Emails;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Infrastructure.Hubs;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.Commands.Account;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.Admin;
using Identity.Application.Queries.Account;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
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
    public async Task GetAccountDossier_And_UpdateAccountDossier_ShouldReadAndSaveDynamicCustomFields()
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
        _adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _adminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _sovereignRepo
            .GetOrCreatePreferenceAsync(adminId, tenantId, Arg.Any<CancellationToken>())
            .Returns(new AdminPreference { Id = Guid.NewGuid(), AdminId = adminId });
        _sovereignRepo
            .GetClubMembershipsAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<AdminClubMembershipReadModel>());

        var customFieldService = Substitute.For<ISetupAccountCustomFieldService>();
        customFieldService
            .GetFieldsForSetupAsync(
                "identity.admin",
                adminId,
                tenantId,
                Arg.Any<CancellationToken>()
            )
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
        var updateHandler = new UpdateAccountDossierCommandHandler(
            _adminRepo,
            _unitOfWork,
            _auditService,
            _localizer,
            _cache,
            customFieldService
        );
        var updateResult = await updateHandler.Handle(
            new UpdateAccountDossierCommand(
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

        _adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(platformAdmin);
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
        Assert.Contains(
            result.Value.Quotas,
            q => q.QuotaCode == "Identity.MaxAdmins" && q.IsUnlimited
        );
    }

    [Fact]
    public async Task UpdateAccountDossier_ShouldFail_WhenRequiredCustomFieldValidationFails()
    {
        // Arrange
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var admin = new Admin
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "admin.ahly",
            Email = "admin@ahly.com",
            FirstName = "Mahmoud",
            LastName = "El-Khatib",
            PasswordHash = "hash",
        };
        _adminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        var customFieldService = Substitute.For<ISetupAccountCustomFieldService>();
        customFieldService
            .SaveFieldsFromSetupAsync(
                "identity.admin",
                adminId,
                tenantId,
                Arg.Any<IReadOnlyDictionary<string, object?>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Failure(
                    new Error(
                        "CustomFields.Required",
                        "Required custom field 'executive_department' cannot be empty.",
                        ErrorType.Validation
                    )
                )
            );

        var updateHandler = new UpdateAccountDossierCommandHandler(
            _adminRepo,
            _unitOfWork,
            _auditService,
            _localizer,
            _cache,
            customFieldService
        );

        // Act
        var result = await updateHandler.Handle(
            new UpdateAccountDossierCommand(
                adminId,
                FirstName: "Mahmoud",
                LastName: "El-Khatib",
                PhoneNumber: "+201000000001",
                CustomFields: new Dictionary<string, object?> { ["executive_department"] = "" }
            ),
            CancellationToken.None
        );

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("CustomFields.Required", result.Error.Code);
    }

    [Theory]
    [InlineData(22, 0, 7, 0, 23, 30, true)]
    [InlineData(22, 0, 7, 0, 3, 15, true)]
    [InlineData(22, 0, 7, 0, 12, 0, false)]
    [InlineData(13, 0, 15, 0, 14, 0, true)]
    [InlineData(13, 0, 15, 0, 16, 0, false)]
    public void NotificationService_IsWithinQuietHours_ShouldEvaluateOvernightAndDaytimeWindowsCorrectly(
        int startHour,
        int startMin,
        int endHour,
        int endMin,
        int nowHour,
        int nowMin,
        bool expectedQuiet
    )
    {
        var prefs = new List<NotificationPreference>
        {
            new()
            {
                UserId = Guid.NewGuid(),
                Channel = NotificationChannel.InApp,
                Category = NotificationCategory.General,
                Enabled = true,
                QuietHoursStart = new TimeSpan(startHour, startMin, 0),
                QuietHoursEnd = new TimeSpan(endHour, endMin, 0),
            },
        };

        var actual = NotificationService.IsWithinQuietHours(
            prefs,
            new TimeSpan(nowHour, nowMin, 0)
        );
        Assert.Equal(expectedQuiet, actual);
    }

    [Fact]
    public async Task UpdateAccountNotifications_ShouldClearQuietHoursWhenDisabled_AndSendTestNotificationShouldDispatchSecurityAlert()
    {
        // Arrange
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);
        _currentUser.TenantId.Returns(tenantId);

        var prefRepo = Substitute.For<INotificationPreferenceRepository>();
        var notifRepo = Substitute.For<INotificationRepository>();

        var existingPref = new NotificationPreference
        {
            Id = Guid.NewGuid(),
            UserId = adminId,
            Channel = NotificationChannel.InApp,
            Category = NotificationCategory.Security,
            Enabled = true,
            QuietHoursStart = new TimeSpan(22, 0, 0),
            QuietHoursEnd = new TimeSpan(7, 0, 0),
        };
        prefRepo
            .GetByUserIdAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(new List<NotificationPreference> { existingPref });
        notifRepo
            .GetByUserIdAsync(
                adminId,
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<bool?>(),
                Arg.Any<NotificationCategory?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((new List<UserNotification>(), 0));
        notifRepo.GetUnreadCountAsync(adminId, Arg.Any<CancellationToken>()).Returns(0);

        var queryHandler = new GetAccountNotificationsQueryHandler(
            _currentUser,
            prefRepo,
            notifRepo,
            _idEncryption,
            _localizer
        );
        _sender
            .Send(Arg.Any<GetAccountNotificationsQuery>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                queryHandler.Handle(ci.Arg<GetAccountNotificationsQuery>(), CancellationToken.None)
            );

        var updateHandler = new UpdateAccountNotificationsCommandHandler(
            _currentUser,
            prefRepo,
            _sender,
            _localizer
        );

        // Act 1 — Disable Quiet Hours (`QuietHoursEnabled: false`)
        var updateResult = await updateHandler.Handle(
            new UpdateAccountNotificationsCommand(
                new UpdateAccountNotificationsRequest(
                    CategoryRules:
                    [
                        new AccountNotificationCategoryRuleDto(
                            "Security",
                            "Security & Zero-Trust Alerts",
                            "Alerts",
                            InAppEnabled: true,
                            EmailEnabled: true,
                            SmsEnabled: false,
                            PushEnabled: true,
                            IsCriticalLocked: true
                        ),
                    ],
                    QuietHoursStart: "22:00",
                    QuietHoursEnd: "07:00",
                    QuietHoursEnabled: false
                )
            ),
            CancellationToken.None
        );

        // Assert 1 — QuietHoursStart and QuietHoursEnd cleared to null and QuietHoursEnabled returned as false
        Assert.True(updateResult.IsSuccess);
        Assert.Null(existingPref.QuietHoursStart);
        Assert.Null(existingPref.QuietHoursEnd);
        Assert.False(updateResult.Value.QuietHoursEnabled);

        // Act 2 — 1-Click Live Test Notification
        var testHandler = new SendTestAccountNotificationCommandHandler(
            _currentUser,
            _notificationService,
            _sender,
            _localizer
        );
        var testResult = await testHandler.Handle(
            new SendTestAccountNotificationCommand("Security"),
            CancellationToken.None
        );

        // Assert 2
        Assert.True(testResult.IsSuccess);
        await _notificationService
            .Received(1)
            .SendAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                NotificationType.Info,
                NotificationTarget.User,
                adminId,
                tenantId,
                NotificationCategory.Security,
                "/account/notifications",
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task UpdateAccountDossier_ShouldUpdateEmailAndUsername_AndDispatchSecurityNotification()
    {
        // Arrange
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var admin = new Admin
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "alex.morgan",
            Email = "alex.morgan@al-ahly.org",
            FirstName = "Alex",
            LastName = "Morgan",
            PasswordHash = "hash",
        };
        _adminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        var updateHandler = new UpdateAccountDossierCommandHandler(
            _adminRepo,
            _unitOfWork,
            _auditService,
            _localizer,
            _cache,
            customFieldService: null,
            notificationService: _notificationService
        );

        // Act
        var result = await updateHandler.Handle(
            new UpdateAccountDossierCommand(
                adminId,
                FirstName: "Alex",
                LastName: "Morgan",
                PhoneNumber: "+20 100 555 0199",
                Email: "alex.executive@al-ahly.org",
                Username: "alex.executive"
            ),
            CancellationToken.None
        );

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("alex.executive@al-ahly.org", admin.Email);
        Assert.Equal("alex.executive", admin.Username);
        await _notificationService
            .Received(1)
            .SendAsync(
                Arg.Is<string>(s => s.Contains("Verified Account Identifier Updated")),
                Arg.Is<string>(s =>
                    s.Contains("alex.executive@al-ahly.org") && s.Contains("alex.executive")
                ),
                NotificationType.Warning,
                NotificationTarget.User,
                adminId,
                tenantId,
                NotificationCategory.Security,
                "/account/dossier",
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task UpdateAccountPreferences_ShouldPersistToastPosition_AndReturnUpdatedDto()
    {
        // Arrange
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);
        _currentUser.TenantId.Returns(tenantId);

        var pref = new AdminPreference
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TenantId = tenantId,
            ToastPosition = "top-right",
            ThemeMode = "dark",
        };

        _sovereignRepo
            .GetOrCreatePreferenceAsync(adminId, tenantId, Arg.Any<CancellationToken>())
            .Returns(pref);

        var getHandler = new GetAccountPreferencesQueryHandler(
            _currentUser,
            _sovereignRepo,
            _unitOfWork,
            _localizer
        );

        _sender
            .Send(Arg.Any<GetAccountPreferencesQuery>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
                getHandler.Handle(
                    callInfo.Arg<GetAccountPreferencesQuery>(),
                    CancellationToken.None
                )
            );

        var updateHandler = new UpdateAccountPreferencesCommandHandler(
            _currentUser,
            _sovereignRepo,
            _unitOfWork,
            _sender,
            _localizer
        );

        // Act - Update to bottom-center
        var result = await updateHandler.Handle(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(
                    ThemeMode: "light",
                    ToastPosition: "bottom-center"
                )
            ),
            CancellationToken.None
        );

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("bottom-center", result.Value.ToastPosition);
        Assert.Equal("light", result.Value.ThemeMode);
        Assert.Equal("bottom-center", pref.ToastPosition);
        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("top-right", true)]
    [InlineData("top-left", true)]
    [InlineData("top-center", true)]
    [InlineData("bottom-right", true)]
    [InlineData("bottom-left", true)]
    [InlineData("bottom-center", true)]
    [InlineData("top-end", true)]
    [InlineData("top-start", true)]
    [InlineData("bottom-end", true)]
    [InlineData("bottom-start", true)]
    [InlineData("middle-screen", false)]
    [InlineData("invalid-corner", false)]
    public void UpdateAccountPreferencesCommandValidator_ShouldValidateToastPosition(
        string position,
        bool shouldBeValid
    )
    {
        var validator = new UpdateAccountPreferencesCommandValidator();
        var cmd = new UpdateAccountPreferencesCommand(
            new UpdateAccountPreferencesRequest(ToastPosition: position)
        );

        var result = validator.Validate(cmd);

        Assert.Equal(shouldBeValid, result.IsValid);
        if (!shouldBeValid)
        {
            Assert.Contains(result.Errors, e => e.PropertyName.Contains("ToastPosition"));
        }
    }

    public sealed record StrictSudoTestCommand(string? StepUpToken)
        : ICommand,
            ISovereignSudoProtectedCommand
    {
        public bool EnforceStrictStepUp => true;
    }
}
