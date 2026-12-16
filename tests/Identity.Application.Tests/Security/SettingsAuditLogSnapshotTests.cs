using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Tenant;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;
using TestCommon.Authorization;

namespace Identity.Application.Tests.Security;

/// <summary>
/// Regression tests verifying <see cref="SettingsAuditLog"/> entries capture sanitized
/// before/after JSON snapshots across branding, safe-mode, and rollback workflows while
/// respecting <see cref="Core.Domain.Abstractions.AuditRedactedAttribute"/> and scrubbing secrets.
/// </summary>
public sealed class SettingsAuditLogSnapshotTests
{
    private static ILocalizer CreateLocalizer()
    {
        var loc = Substitute.For<ILocalizer>();
        loc[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        loc[Arg.Any<string>(), Arg.Any<object[]>()].Returns(ci => ci.ArgAt<string>(0));
        return loc;
    }

    [Fact]
    public void BuildSanitizedEntitySnapshot_ExcludesAuditRedactedAndSecretProperties()
    {
        var admin = new Admin
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            Username = "security.auditor",
            FirstName = "Tariq",
            LastName = "Nasser",
            Email = "tariq.secret-pii@club.example",
            PasswordHash = "$2a$11$super-secret-bcrypt-hash",
            TwoFactorSecret = "JBSWY3DPEHPK3PXP",
            BackupCodesJson = "[\"111111\",\"222222\"]",
            AdminSettingsJson =
                "{\"theme\":\"dark\",\"apiKey\":\"sk_live_should_redact\",\"webhookSecret\":\"whsec_999\"}",
            IsActive = true,
        };

        var snapshot = SettingsAuditSnapshotHelper.BuildSanitizedEntitySnapshot(admin);

        snapshot.Should().Contain("\"IsActive\":true");
        snapshot.Should().NotContain("security.auditor");
        snapshot.Should().NotContain("\"theme\":\"dark\"");
        snapshot.Should().NotContain("$2a$11$super-secret-bcrypt-hash");
        snapshot.Should().NotContain("JBSWY3DPEHPK3PXP");
        snapshot.Should().NotContain("111111");
        snapshot.Should().NotContain("tariq.secret-pii@club.example");
        snapshot.Should().NotContain("sk_live_should_redact");
        snapshot.Should().NotContain("whsec_999");

        var tenantSettings = new TenantSettings
        {
            Id = Guid.NewGuid(),
            TenantId = admin.TenantId!.Value,
            CompanyName = "Al-Ahly SC",
            PasswordMinLength = 12,
            PasswordRequireUppercase = true,
            LoginBrandingJson =
                "{\"primaryColor\":\"#cc0000\",\"apiKey\":\"sk_live_should_redact\",\"webhookSecret\":\"whsec_999\"}",
        };
        var settingsSnapshot = SettingsAuditSnapshotHelper.BuildSanitizedEntitySnapshot(
            tenantSettings
        );
        settingsSnapshot.Should().Contain("\"CompanyName\":\"Al-Ahly SC\"");
        settingsSnapshot.Should().Contain("\"PasswordMinLength\":12");
        settingsSnapshot.Should().Contain("\"PasswordRequireUppercase\":true");
        settingsSnapshot
            .Should()
            .Contain($"\"apiKey\":\"{SettingsAuditSnapshotHelper.RedactedPlaceholder}\"");
        settingsSnapshot
            .Should()
            .Contain($"\"webhookSecret\":\"{SettingsAuditSnapshotHelper.RedactedPlaceholder}\"");
        settingsSnapshot.Should().NotContain("sk_live_should_redact");
        settingsSnapshot.Should().NotContain("whsec_999");
    }

    [Fact]
    public async Task PublishTenantBrandingCommandHandler_WritesSanitizedBeforeAndAfterSnapshots()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Al-Ahly SC",
            Code = "AHLY",
            Settings = new TenantSettings
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                SettingsVersion = 3,
                LoginBrandingJson = "{\"primaryColor\":\"#111111\"}",
                AuthPagesBrandingJson = "{\"headline\":\"Before Auth\"}",
                DraftBrandingJson =
                    "{\"primaryColor\":\"#cc0000\",\"clientSecret\":\"secret_val\"}",
                DraftAuthPagesBrandingJson = "{\"headline\":\"Published Auth\"}",
            },
        };

        SettingsAuditLog? recorded = null;
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(tenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(tenant);
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);
        var customRepo = Substitute.For<ICustomizationRepository>();
        await customRepo.AddAuditLogAsync(
            Arg.Do<SettingsAuditLog>(e => recorded = e),
            Arg.Any<CancellationToken>()
        );
        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantId)
            .WithId(adminId)
            .WithPermissions("tenants.update");

        var handler = new PublishTenantBrandingCommandHandler(
            tenantRepo,
            customRepo,
            uow,
            caller,
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new PublishTenantBrandingCommand(3),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        recorded.Should().NotBeNull();
        recorded!.ChangeType.Should().Be("publish");
        recorded.PreviousValueJson.Should().NotBeNullOrWhiteSpace();
        recorded.NewValueJson.Should().NotBeNullOrWhiteSpace();

        using var prevDoc = JsonDocument.Parse(recorded.PreviousValueJson!);
        prevDoc.RootElement.GetProperty("_schemaVersion").GetInt32().Should().Be(1);
        prevDoc.RootElement.GetProperty("scope").GetString().Should().Be("tenant");
        prevDoc
            .RootElement.GetProperty("loginBrandingJson")
            .GetProperty("primaryColor")
            .GetString()
            .Should()
            .Be("#111111");

        using var nextDoc = JsonDocument.Parse(recorded.NewValueJson!);
        nextDoc
            .RootElement.GetProperty("loginBrandingJson")
            .GetProperty("primaryColor")
            .GetString()
            .Should()
            .Be("#cc0000");
        nextDoc
            .RootElement.GetProperty("loginBrandingJson")
            .GetProperty("clientSecret")
            .GetString()
            .Should()
            .Be(SettingsAuditSnapshotHelper.RedactedPlaceholder);
        nextDoc
            .RootElement.GetProperty("authPagesBrandingJson")
            .GetProperty("headline")
            .GetString()
            .Should()
            .Be("Published Auth");
        recorded.NewValueJson.Should().NotContain("secret_val");
    }

    [Fact]
    public async Task ResetBrandingToDefaultCommandHandler_CapturesPreviousDraftsBeforeResetting_ForTenantAndSystem()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Al-Ahly SC",
            Code = "AHLY",
            Settings = new TenantSettings
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                SettingsVersion = 5,
                LoginBrandingJson = "{\"primaryColor\":\"#222222\"}",
                DraftBrandingJson = "{\"primaryColor\":\"#ff9900\"}",
                DraftAuthPagesBrandingJson = "{\"headline\":\"Unsaved Draft Auth\"}",
            },
        };

        var recordedEntries = new List<SettingsAuditLog>();
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(tenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(tenant);
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);
        var customRepo = Substitute.For<ICustomizationRepository>();
        await customRepo.AddAuditLogAsync(
            Arg.Do<SettingsAuditLog>(e => recordedEntries.Add(e)),
            Arg.Any<CancellationToken>()
        );
        customRepo
            .GetSystemSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(
                new SystemSettings
                {
                    Id = Guid.NewGuid(),
                    SettingsVersion = 2,
                    LoginBrandingJson = "{\"primaryColor\":\"#004488\"}",
                    DraftBrandingJson = "{\"primaryColor\":\"#aa00ff\"}",
                }
            );
        var themeRepo = Substitute.For<ILoginThemeRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        var tenantCaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantId)
            .WithId(adminId)
            .WithPermissions("tenants.update");
        var handler = new ResetBrandingToDefaultCommandHandler(
            tenantRepo,
            customRepo,
            themeRepo,
            uow,
            tenantCaller,
            CreateLocalizer()
        );

        var tenantReset = await handler.Handle(
            new ResetBrandingToDefaultCommand(ResetType.Published),
            CancellationToken.None
        );
        tenantReset.IsSuccess.Should().BeTrue();

        var systemCaller = FakeCurrentUser
            .SystemProtectedAdmin()
            .ForTenant(null)
            .WithId(adminId)
            .WithPermissions("system_settings.update");
        var systemHandler = new ResetBrandingToDefaultCommandHandler(
            tenantRepo,
            customRepo,
            themeRepo,
            uow,
            systemCaller,
            CreateLocalizer()
        );

        var systemReset = await systemHandler.Handle(
            new ResetBrandingToDefaultCommand(ResetType.Published),
            CancellationToken.None
        );
        systemReset.IsSuccess.Should().BeTrue();

        recordedEntries.Should().HaveCount(2);

        var tenantAudit = recordedEntries[0];
        tenantAudit.PreviousValueJson.Should().Contain("#ff9900");
        tenantAudit.PreviousValueJson.Should().Contain("Unsaved Draft Auth");
        tenantAudit.NewValueJson.Should().Contain("#222222");

        var systemAudit = recordedEntries[1];
        systemAudit.TenantId.Should().BeNull();
        systemAudit.ChangeType.Should().Be("system_reset-published");
        systemAudit.PreviousValueJson.Should().Contain("#aa00ff");
        systemAudit.NewValueJson.Should().Contain("#004488");
    }

    [Fact]
    public async Task DiscardDraftBrandingCommandHandler_RecordsAllClearedDraftFields_ForTenantAndSystem()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Al-Ahly SC",
            Code = "AHLY",
            Settings = new TenantSettings
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                SettingsVersion = 4,
                DraftBrandingJson = "{\"primaryColor\":\"#123456\"}",
                DraftAuthPagesBrandingJson = "{\"headline\":\"Discard Auth\"}",
                DraftDashboardThemeJson = "{\"accent\":\"gold\"}",
            },
        };

        var recordedEntries = new List<SettingsAuditLog>();
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(tenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(tenant);
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);
        var customRepo = Substitute.For<ICustomizationRepository>();
        await customRepo.AddAuditLogAsync(
            Arg.Do<SettingsAuditLog>(e => recordedEntries.Add(e)),
            Arg.Any<CancellationToken>()
        );
        customRepo
            .GetSystemSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(
                new SystemSettings
                {
                    Id = Guid.NewGuid(),
                    SettingsVersion = 7,
                    DraftBrandingJson = "{\"primaryColor\":\"#987654\"}",
                    DraftDashboardThemeJson = "{\"sidebar\":\"slate\"}",
                }
            );
        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        var tenantHandler = new DiscardDraftBrandingCommandHandler(
            tenantRepo,
            customRepo,
            uow,
            FakeCurrentUser
                .Authenticated()
                .ForTenant(tenantId)
                .WithId(adminId)
                .WithPermissions("tenants.update"),
            CreateLocalizer()
        );
        var tenantResult = await tenantHandler.Handle(
            new DiscardDraftBrandingCommand(),
            CancellationToken.None
        );
        tenantResult.IsSuccess.Should().BeTrue();
        tenant.Settings.DraftBrandingJson.Should().BeNull();
        tenant.Settings.DraftAuthPagesBrandingJson.Should().BeNull();
        tenant.Settings.DraftDashboardThemeJson.Should().BeNull();

        var systemHandler = new DiscardDraftBrandingCommandHandler(
            tenantRepo,
            customRepo,
            uow,
            FakeCurrentUser
                .SystemProtectedAdmin()
                .ForTenant(null)
                .WithId(adminId)
                .WithPermissions("system_settings.update"),
            CreateLocalizer()
        );
        var systemResult = await systemHandler.Handle(
            new DiscardDraftBrandingCommand(),
            CancellationToken.None
        );
        systemResult.IsSuccess.Should().BeTrue();

        recordedEntries.Should().HaveCount(2);

        var tenantAudit = recordedEntries[0];
        tenantAudit.PreviousValueJson.Should().Contain("#123456");
        tenantAudit.PreviousValueJson.Should().Contain("Discard Auth");
        tenantAudit.PreviousValueJson.Should().Contain("gold");
        using (var clearedDoc = JsonDocument.Parse(tenantAudit.NewValueJson!))
        {
            clearedDoc
                .RootElement.GetProperty("draftBrandingJson")
                .ValueKind.Should()
                .Be(JsonValueKind.Null);
            clearedDoc
                .RootElement.GetProperty("draftAuthPagesBrandingJson")
                .ValueKind.Should()
                .Be(JsonValueKind.Null);
            clearedDoc
                .RootElement.GetProperty("draftDashboardThemeJson")
                .ValueKind.Should()
                .Be(JsonValueKind.Null);
        }

        var systemAudit = recordedEntries[1];
        systemAudit.ChangeType.Should().Be("system_draft-discard");
        systemAudit.PreviousValueJson.Should().Contain("#987654");
        systemAudit.PreviousValueJson.Should().Contain("slate");
        systemAudit.NewValueJson.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task ToggleSafeModeCommandHandler_LogsRealBeforeAndAfterSafeModeSnapshots()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Al-Ahly SC",
            Code = "AHLY",
            Settings = new TenantSettings
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                IsSafeMode = false,
                SettingsVersion = 8,
            },
        };

        SettingsAuditLog? recorded = null;
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(tenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(tenant);
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);
        var customRepo = Substitute.For<ICustomizationRepository>();
        await customRepo.AddAuditLogAsync(
            Arg.Do<SettingsAuditLog>(e => recorded = e),
            Arg.Any<CancellationToken>()
        );
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("enc_tenant").Returns(tenantId);
        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        var handler = new ToggleSafeModeCommandHandler(
            tenantRepo,
            customRepo,
            idEncryption,
            uow,
            FakeCurrentUser
                .SystemProtectedAdmin()
                .ForTenant(null)
                .WithId(adminId)
                .WithPermissions("system_settings.update"),
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new ToggleSafeModeCommand("enc_tenant", Enable: true),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        recorded.Should().NotBeNull();
        recorded!.ChangeType.Should().Be("safe-mode-on");

        using var prevDoc = JsonDocument.Parse(recorded.PreviousValueJson!);
        prevDoc.RootElement.GetProperty("isSafeMode").GetBoolean().Should().BeFalse();

        using var nextDoc = JsonDocument.Parse(recorded.NewValueJson!);
        nextDoc.RootElement.GetProperty("isSafeMode").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task RollbackTenantSettingsCommandHandler_RestoresBothStructuredAndLegacySnapshotsAndLogsAudit()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Al-Ahly SC",
            Code = "AHLY",
            Settings = new TenantSettings
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                SettingsVersion = 4,
                LoginBrandingJson = "{\"primaryColor\":\"#cc0000\"}",
                AuthPagesBrandingJson = "{\"headline\":\"New Auth\"}",
                DashboardThemeJson = "{\"sidebarStyle\":\"red\"}",
                DraftBrandingJson = "{\"primaryColor\":\"#draft\"}",
            },
        };

        var structuredPrevious = SettingsAuditSnapshotHelper.BuildPublishedBrandingSnapshot(
            scope: "tenant",
            loginBrandingJson: "{\"primaryColor\":\"#102030\"}",
            authPagesBrandingJson: null,
            dashboardThemeJson: "{\"sidebarStyle\":\"navy\",\"injectedScript\":\"alert(1)\"}",
            includeAuthPagesField: true,
            includeDashboardThemeField: true
        );

        var targetAudit = new SettingsAuditLog
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ChangedByAdminId = adminId,
            ChangeType = "publish",
            PreviousValueJson = structuredPrevious,
            NewValueJson = "{}",
            VersionNumber = 3,
        };

        var recordedEntries = new List<SettingsAuditLog>();
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(tenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(tenant);
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);
        var customRepo = Substitute.For<ICustomizationRepository>();
        customRepo
            .GetAuditLogByVersionAsync(tenantId, 3, Arg.Any<CancellationToken>())
            .Returns(targetAudit);
        customRepo
            .GetAuditLogByVersionAsync(tenantId, 2, Arg.Any<CancellationToken>())
            .Returns(
                new SettingsAuditLog
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ChangedByAdminId = adminId,
                    ChangeType = "publish",
                    PreviousValueJson = "{\"primaryColor\":\"#223344\"}",
                    VersionNumber = 2,
                }
            );
        await customRepo.AddAuditLogAsync(
            Arg.Do<SettingsAuditLog>(e => recordedEntries.Add(e)),
            Arg.Any<CancellationToken>()
        );
        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        var handler = new RollbackTenantSettingsCommandHandler(
            tenantRepo,
            customRepo,
            uow,
            FakeCurrentUser
                .Authenticated()
                .ForTenant(tenantId)
                .WithId(adminId)
                .WithPermissions("tenants.update"),
            CreateLocalizer()
        );

        var structuredRollback = await handler.Handle(
            new RollbackTenantSettingsCommand(3),
            CancellationToken.None
        );
        structuredRollback.IsSuccess.Should().BeTrue();
        tenant.Settings.LoginBrandingJson.Should().Be("{\"primaryColor\":\"#102030\"}");
        tenant.Settings.AuthPagesBrandingJson.Should().BeNull();
        tenant.Settings.DashboardThemeJson.Should().Contain("\"sidebarStyle\":\"navy\"");
        tenant.Settings.DashboardThemeJson.Should().NotContain("injectedScript");
        tenant.Settings.DraftBrandingJson.Should().BeNull();

        var legacyRollback = await handler.Handle(
            new RollbackTenantSettingsCommand(2),
            CancellationToken.None
        );
        legacyRollback.IsSuccess.Should().BeTrue();
        tenant.Settings.LoginBrandingJson.Should().Be("{\"primaryColor\":\"#223344\"}");

        recordedEntries.Should().HaveCount(2);
        recordedEntries[0].PreviousValueJson.Should().Contain("#cc0000");
        recordedEntries[0].NewValueJson.Should().Contain("#102030");
        recordedEntries[1].NewValueJson.Should().Contain("#223344");
    }

    [Fact]
    public async Task PublishAndRollback_PreserveAuthPagesPasswordRoutesAndUiCopy_WhileRedactingEmbeddedSecrets()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var authPagesDraft =
            "{\"pages\":{\"forgot-password\":{\"headline\":\"Reset Password\",\"passwordLabel\":\"Work Email\",\"passwordPlaceholder\":\"name@club.com\"},\"reset-password\":{\"headline\":\"Choose New Password\",\"clientSecret\":\"raw_secret_123\"},\"force-change-password\":{\"title\":\"Update Password\"},\"verify-2fa\":{\"title\":\"Enter 2FA Code\",\"twoFactorSecret\":\"JBSWY3DPEHPK3PXP\"}}}";

        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Al-Ahly SC",
            Code = "AHLY",
            Settings = new TenantSettings
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                SettingsVersion = 5,
                LoginBrandingJson = "{\"primaryColor\":\"#111111\"}",
                AuthPagesBrandingJson =
                    "{\"pages\":{\"forgot-password\":{\"headline\":\"Original Forgot\",\"passwordLabel\":\"Email Before\"},\"reset-password\":{\"headline\":\"Original Reset\"}}}",
                DraftBrandingJson = "{\"primaryColor\":\"#cc0000\"}",
                DraftAuthPagesBrandingJson = authPagesDraft,
            },
        };

        var auditLogs = new List<SettingsAuditLog>();
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(tenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(tenant);
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);
        var customRepo = Substitute.For<ICustomizationRepository>();
        await customRepo.AddAuditLogAsync(
            Arg.Do<SettingsAuditLog>(e => auditLogs.Add(e)),
            Arg.Any<CancellationToken>()
        );
        customRepo
            .GetAuditLogByVersionAsync(tenantId, 6, Arg.Any<CancellationToken>())
            .Returns(_ => auditLogs.Single(a => a.VersionNumber == 6));
        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantId)
            .WithId(adminId)
            .WithPermissions("tenants.update");

        var publishHandler = new PublishTenantBrandingCommandHandler(
            tenantRepo,
            customRepo,
            uow,
            caller,
            CreateLocalizer()
        );
        var publishResult = await publishHandler.Handle(
            new PublishTenantBrandingCommand(5),
            CancellationToken.None
        );
        publishResult.IsSuccess.Should().BeTrue();

        var publishedAudit = auditLogs.Single();
        publishedAudit.NewValueJson.Should().Contain("\"forgot-password\"");
        publishedAudit.NewValueJson.Should().Contain("\"reset-password\"");
        publishedAudit.NewValueJson.Should().Contain("\"force-change-password\"");
        publishedAudit.NewValueJson.Should().Contain("\"verify-2fa\"");
        publishedAudit.NewValueJson.Should().Contain("\"passwordLabel\":\"Work Email\"");
        publishedAudit.NewValueJson.Should().Contain("\"passwordPlaceholder\":\"name@club.com\"");
        publishedAudit
            .NewValueJson.Should()
            .Contain($"\"clientSecret\":\"{SettingsAuditSnapshotHelper.RedactedPlaceholder}\"");
        publishedAudit
            .NewValueJson.Should()
            .Contain($"\"twoFactorSecret\":\"{SettingsAuditSnapshotHelper.RedactedPlaceholder}\"");
        publishedAudit.NewValueJson.Should().NotContain("raw_secret_123");
        publishedAudit.NewValueJson.Should().NotContain("JBSWY3DPEHPK3PXP");

        var rollbackHandler = new RollbackTenantSettingsCommandHandler(
            tenantRepo,
            customRepo,
            uow,
            caller,
            CreateLocalizer()
        );
        var rollbackResult = await rollbackHandler.Handle(
            new RollbackTenantSettingsCommand(6),
            CancellationToken.None
        );
        rollbackResult.IsSuccess.Should().BeTrue();

        tenant.Settings.AuthPagesBrandingJson.Should().Contain("\"forgot-password\"");
        tenant.Settings.AuthPagesBrandingJson.Should().Contain("\"Original Forgot\"");
        tenant
            .Settings.AuthPagesBrandingJson.Should()
            .Contain("\"passwordLabel\":\"Email Before\"");
        tenant.Settings.AuthPagesBrandingJson.Should().Contain("\"reset-password\"");
        tenant.Settings.AuthPagesBrandingJson.Should().Contain("\"Original Reset\"");
    }
}
