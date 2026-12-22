using System.Data.Common;
using System.Text.Json;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Account;
using Identity.Application.Commands.Tenant;
using Identity.Application.DTOs.Account;
using Identity.Application.Queries.Account;
using Identity.Application.Queries.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NSubstitute;
using TestCommon.Authorization;

namespace Identity.Application.Tests.Account;

/// <summary>
/// Security, ownership-boundary, impersonation-guard, zero-write GET hydration, optimistic concurrency,
/// typed validation, and S05 record display preference tests for SCRIPE-826 (UX-DEC-07-E).
/// </summary>
public sealed class SettingsOwnershipAndSafePersistenceTests
{
    private sealed class WriteSqlCounterInterceptor : DbCommandInterceptor
    {
        public int WriteStatementCount { get; private set; }

        public override InterceptionResult<int> NonQueryExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result
        )
        {
            CountIfWrite(command.CommandText);
            return base.NonQueryExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            CountIfWrite(command.CommandText);
            return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result
        )
        {
            CountIfWrite(command.CommandText);
            return base.ReaderExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default
        )
        {
            CountIfWrite(command.CommandText);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }

        private void CountIfWrite(string? sql)
        {
            if (string.IsNullOrWhiteSpace(sql))
                return;

            var trimmed = sql.TrimStart();
            if (
                trimmed.StartsWith("INSERT", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("UPDATE", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("DELETE", StringComparison.OrdinalIgnoreCase)
            )
            {
                WriteStatementCount++;
            }
        }
    }

    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        return l;
    }

    [Fact]
    public async Task PersonalAccountMutations_ShouldRejectActiveImpersonation_With403()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var impersonatingUser = Substitute.For<ICurrentUser>();
        impersonatingUser.Id.Returns(adminId);
        impersonatingUser.TenantId.Returns(tenantId);
        impersonatingUser.EffectiveTenantId.Returns(tenantId);
        impersonatingUser.IsImpersonating.Returns(true);

        var sovereignRepo = Substitute.For<ISovereignAccountRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var sender = Substitute.For<ISender>();
        var localizer = CreateLocalizer();

        // 1. PUT /account/preferences
        var putPrefs = new UpdateAccountPreferencesCommandHandler(
            impersonatingUser,
            sovereignRepo,
            uow,
            sender,
            localizer
        );
        var putPrefsResult = await putPrefs.Handle(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(ThemeMode: "light")
            ),
            CancellationToken.None
        );
        putPrefsResult.IsFailure.Should().BeTrue();
        putPrefsResult.Error.Code.Should().Be(ErrorCodes.ImpersonationWriteForbidden);

        // 2. PATCH /account/preferences/record-display
        var patchDisplay = new PatchAccountRecordDisplayPreferencesCommandHandler(
            impersonatingUser,
            sovereignRepo,
            uow,
            sender,
            localizer
        );
        var patchDisplayResult = await patchDisplay.Handle(
            new PatchAccountRecordDisplayPreferencesCommand(
                new PatchAccountRecordDisplayPreferencesRequest(GlobalViewMode: "side_sheet")
            ),
            CancellationToken.None
        );
        patchDisplayResult.IsFailure.Should().BeTrue();
        patchDisplayResult.Error.Code.Should().Be(ErrorCodes.ImpersonationWriteForbidden);

        // 3. PUT /account/notifications
        var notifRepo = Substitute.For<INotificationPreferenceRepository>();
        var putNotif = new UpdateAccountNotificationsCommandHandler(
            impersonatingUser,
            notifRepo,
            uow,
            sender,
            localizer
        );
        var putNotifResult = await putNotif.Handle(
            new UpdateAccountNotificationsCommand(new UpdateAccountNotificationsRequest()),
            CancellationToken.None
        );
        putNotifResult.IsFailure.Should().BeTrue();
        putNotifResult.Error.Code.Should().Be(ErrorCodes.ImpersonationWriteForbidden);

        // 4. POST /account/notifications/test
        var notifService = Substitute.For<INotificationService>();
        var sendTest = new SendTestAccountNotificationCommandHandler(
            impersonatingUser,
            notifService,
            sender,
            localizer
        );
        var sendTestResult = await sendTest.Handle(
            new SendTestAccountNotificationCommand("Security"),
            CancellationToken.None
        );
        sendTestResult.IsFailure.Should().BeTrue();
        sendTestResult.Error.Code.Should().Be(ErrorCodes.ImpersonationWriteForbidden);

        // 5. PUT /customization/admins/settings
        var adminRepo = Substitute.For<IUserRepository>();
        var putAdminSettings = new UpdateCurrentAdminSettingsCommandHandler(
            adminRepo,
            uow,
            impersonatingUser,
            localizer
        );
        var putAdminSettingsResult = await putAdminSettings.Handle(
            new UpdateCurrentAdminSettingsCommand("""{"theme":"dark"}"""),
            CancellationToken.None
        );
        putAdminSettingsResult.IsFailure.Should().BeTrue();
        putAdminSettingsResult.Error.Code.Should().Be(ErrorCodes.Forbidden);

        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetAccountPreferences_OnMissingRow_ShouldExecuteZeroDatabaseWrites_AndReturnDefaults()
    {
        await using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();

        var seedOptions = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .Options;
        await using (
            var seedDb = new SqlServerIdentityDbContext(
                seedOptions,
                new DatabaseOptions { Provider = "SqlServer" },
                FakeCurrentUser.SystemProtectedAdmin().WithId(Guid.NewGuid())
            )
        )
        {
            await seedDb.Database.EnsureCreatedAsync();
        }

        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var currentUser = FakeCurrentUser.Authenticated().ForTenant(tenantId).WithId(adminId);
        var interceptor = new WriteSqlCounterInterceptor();

        var readOptions = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .AddInterceptors(interceptor)
            .Options;
        await using var readDb = new SqlServerIdentityDbContext(
            readOptions,
            new DatabaseOptions { Provider = "SqlServer" },
            currentUser
        );

        var repo = new SovereignAccountRepository(readDb);
        var handler = new GetAccountPreferencesQueryHandler(currentUser, repo, CreateLocalizer());

        var result = await handler.Handle(new GetAccountPreferencesQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        interceptor.WriteStatementCount.Should().Be(0);
        result.Value.RecordDisplay.Should().NotBeNull();
        result.Value.RecordDisplay!.Global.ViewMode.Should().Be("adaptive");
        result.Value.RecordDisplay.Global.EditMode.Should().Be("adaptive");
        result.Value.RecordDisplay.Registries.Should().BeEmpty();
        (await readDb.AdminPreferences.IgnoreQueryFilters().CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task PatchRecordDisplayPreferences_ShouldRequireRowVersionOnExistingRow_IsolateContexts_AndPreserveSavedPresets()
    {
        var adminId = Guid.NewGuid();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.TenantId.Returns(tenantA);
        currentUser.ContextTenantId.Returns(tenantA);
        currentUser.IsImpersonating.Returns(false);

        UserPreference? storedPref = null;
        var sovereignRepo = Substitute.For<ISovereignAccountRepository>();
        sovereignRepo
            .GetPreferenceReadOnlyAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(_ => storedPref);
        sovereignRepo
            .GetOrCreatePreferenceTrackedAsync(
                adminId,
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ =>
            {
                var existed = storedPref is not null;
                storedPref ??= new UserPreference
                {
                    Id = Guid.NewGuid(),
                    AdminId = adminId,
                    TenantId = tenantA,
                    SavedPresetsJson =
                        """[{"id":"p1","name":"Saved View 1","module":"CRM","isDefault":true}]""",
                    StartupPreferencesJson =
                        """{"platform":{"target":"hub","updatedAtUtc":"2026-12-18T00:00:00Z"}}""",
                };
                return (storedPref, existed);
            });

        var uow = Substitute.For<IIdentityUnitOfWork>();
        var localizer = CreateLocalizer();
        var getHandler = new GetAccountPreferencesQueryHandler(
            currentUser,
            sovereignRepo,
            localizer
        );
        var sender = Substitute.For<ISender>();
        sender
            .Send(Arg.Any<GetAccountPreferencesQuery>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                getHandler.Handle(ci.Arg<GetAccountPreferencesQuery>(), CancellationToken.None)
            );

        var patchHandler = new PatchAccountRecordDisplayPreferencesCommandHandler(
            currentUser,
            sovereignRepo,
            uow,
            sender,
            localizer
        );

        // 1. Initial row creation succeeds without RowVersion
        var createRes = await patchHandler.Handle(
            new PatchAccountRecordDisplayPreferencesCommand(
                new PatchAccountRecordDisplayPreferencesRequest(
                    GlobalViewMode: "side_sheet",
                    GlobalEditMode: "dialog"
                )
            ),
            CancellationToken.None
        );
        createRes.IsSuccess.Should().BeTrue();
        createRes.Value.RecordDisplay!.Global.ViewMode.Should().Be("side_sheet");
        createRes.Value.RecordDisplay.Global.EditMode.Should().Be("dialog");
        var v1 = createRes.Value.RowVersion!;
        v1.Should().NotBeNull();

        // 2. Missing RowVersion on existing row -> 409 Conflict
        var missingRvRes = await patchHandler.Handle(
            new PatchAccountRecordDisplayPreferencesCommand(
                new PatchAccountRecordDisplayPreferencesRequest(
                    RegistryKey: "crm.leads",
                    RegistryViewMode: "split_view"
                )
            ),
            CancellationToken.None
        );
        missingRvRes.IsFailure.Should().BeTrue();
        missingRvRes.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);

        // 3. Stale RowVersion -> 409 Conflict
        var staleRvRes = await patchHandler.Handle(
            new PatchAccountRecordDisplayPreferencesCommand(
                new PatchAccountRecordDisplayPreferencesRequest(
                    RegistryKey: "crm.leads",
                    RegistryViewMode: "split_view"
                )
                {
                    RowVersion = Guid.NewGuid().ToByteArray(),
                }
            ),
            CancellationToken.None
        );
        staleRvRes.IsFailure.Should().BeTrue();
        staleRvRes.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);

        // 4. Valid RowVersion patches ONLY crm.leads without touching global or SavedPresetsJson
        var reg1Res = await patchHandler.Handle(
            new PatchAccountRecordDisplayPreferencesCommand(
                new PatchAccountRecordDisplayPreferencesRequest(
                    RegistryKey: "crm.leads",
                    RegistryViewMode: "split_view",
                    RegistryEditMode: "full_page"
                )
                {
                    RowVersion = v1,
                }
            ),
            CancellationToken.None
        );
        reg1Res.IsSuccess.Should().BeTrue();
        reg1Res.Value.RecordDisplay!.Global.ViewMode.Should().Be("side_sheet");
        reg1Res.Value.RecordDisplay.Registries["crm.leads"].ViewMode.Should().Be("split_view");
        reg1Res.Value.RecordDisplay.Registries["crm.leads"].EditMode.Should().Be("full_page");
        storedPref!.SavedPresetsJson.Should().Contain("Saved View 1");
        storedPref.StartupPreferencesJson.Should().Contain("platform");
        var v2 = reg1Res.Value.RowVersion!;

        // 5. Patch sibling registry identity.admins, then reset ONLY crm.leads
        var reg2Res = await patchHandler.Handle(
            new PatchAccountRecordDisplayPreferencesCommand(
                new PatchAccountRecordDisplayPreferencesRequest(
                    RegistryKey: "identity.admins",
                    RegistryViewMode: "expanded_row"
                )
                {
                    RowVersion = v2,
                }
            ),
            CancellationToken.None
        );
        reg2Res.IsSuccess.Should().BeTrue();
        var v3 = reg2Res.Value.RowVersion!;

        var resetRes = await patchHandler.Handle(
            new PatchAccountRecordDisplayPreferencesCommand(
                new PatchAccountRecordDisplayPreferencesRequest(
                    RegistryKey: "crm.leads",
                    ResetRegistryOverride: true
                )
                {
                    RowVersion = v3,
                }
            ),
            CancellationToken.None
        );
        resetRes.IsSuccess.Should().BeTrue();
        resetRes.Value.RecordDisplay!.Global.ViewMode.Should().Be("side_sheet");
        resetRes.Value.RecordDisplay.Global.EditMode.Should().Be("dialog");
        resetRes.Value.RecordDisplay.Registries.ContainsKey("crm.leads").Should().BeFalse();
        resetRes
            .Value.RecordDisplay.Registries["identity.admins"]
            .ViewMode.Should()
            .Be("expanded_row");
        storedPref.SavedPresetsJson.Should().Contain("Saved View 1");

        // 6. Cross-tenant context isolation: switching ContextTenantId to tenantB sees clean defaults
        currentUser.ContextTenantId.Returns(tenantB);
        var tenantBRes = await getHandler.Handle(
            new GetAccountPreferencesQuery(),
            CancellationToken.None
        );
        tenantBRes.IsSuccess.Should().BeTrue();
        tenantBRes.Value.RecordDisplay!.Global.ViewMode.Should().Be("adaptive");
        tenantBRes.Value.RecordDisplay.Registries.Should().BeEmpty();
    }

    [Fact]
    public async Task FiveScopeOwnershipAndReadRowVersionParity_ShouldEnforceBoundaries()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var localizer = CreateLocalizer();
        var uow = Substitute.For<IIdentityUnitOfWork>();

        // 1. AdminSettings read exposes RowVersion & write rejects stale RowVersion (My Account legacy)
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "owner",
            Email = "owner@club.test",
            PasswordHash = "hash",
        };
        admin.UpdateAdminSettings("""{"theme":"dark"}""");
        admin.AdvanceRowVersion();

        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo.GetByIdIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        adminRepo
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(admin);

        var tenantUser = FakeCurrentUser.Authenticated().ForTenant(tenantId).WithId(adminId);
        var getAdminSettings = new GetCurrentAdminSettingsQueryHandler(
            adminRepo,
            tenantUser,
            localizer
        );
        var adminSettingsRes = await getAdminSettings.Handle(
            new GetCurrentAdminSettingsQuery(),
            CancellationToken.None
        );
        adminSettingsRes.IsSuccess.Should().BeTrue();
        adminSettingsRes.Value.RowVersion.Should().NotBeNull();
        adminSettingsRes.Value.RowVersion!.SequenceEqual(admin.RowVersion!).Should().BeTrue();

        var updateAdminSettings = new UpdateCurrentAdminSettingsCommandHandler(
            adminRepo,
            uow,
            tenantUser,
            localizer
        );
        var staleAdminRes = await updateAdminSettings.Handle(
            new UpdateCurrentAdminSettingsCommand("""{"theme":"light"}""")
            {
                RowVersion = Guid.NewGuid().ToByteArray(),
            },
            CancellationToken.None
        );
        staleAdminRes.IsFailure.Should().BeTrue();
        staleAdminRes.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);

        // 2. Platform SystemSettings read exposes RowVersion, blocks tenant callers, & rejects stale RowVersion
        var sysSettings = new SystemSettings { Id = Guid.NewGuid(), DefaultCompanyName = "SCRIPE" };
        sysSettings.AdvanceRowVersion();
        var customRepo = Substitute.For<ICustomizationRepository>();
        customRepo.GetSystemSettingsAsync(Arg.Any<CancellationToken>()).Returns(sysSettings);

        var getSysAsTenant = new GetSystemSettingsQueryHandler(customRepo, tenantUser);
        var tenantSysRead = await getSysAsTenant.Handle(
            new GetSystemSettingsQuery(),
            CancellationToken.None
        );
        tenantSysRead.IsFailure.Should().BeTrue();
        tenantSysRead.Error.Code.Should().Be("SystemSettings.PlatformAdminRequired");

        var platformAdmin = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithId(Guid.NewGuid())
            .WithPermissions("system_settings.view", "system_settings.update");
        var getSysAsPlatform = new GetSystemSettingsQueryHandler(customRepo, platformAdmin);
        var platformSysRead = await getSysAsPlatform.Handle(
            new GetSystemSettingsQuery(),
            CancellationToken.None
        );
        platformSysRead.IsSuccess.Should().BeTrue();
        platformSysRead.Value.RowVersion.Should().NotBeNull();
        platformSysRead.Value.RowVersion!.SequenceEqual(sysSettings.RowVersion!).Should().BeTrue();

        var updateSys = new UpdateSystemSettingsCommandHandler(customRepo, uow, platformAdmin);
        var staleSysRes = await updateSys.Handle(
            new UpdateSystemSettingsCommand(DefaultCompanyName: "Other")
            {
                RowVersion = Guid.NewGuid().ToByteArray(),
            },
            CancellationToken.None
        );
        staleSysRes.IsFailure.Should().BeTrue();
        staleSysRes.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);

        // 3. Organization branding endpoint rejects Security policy mutation & Platform quota mutation
        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Club A",
            Code = "club-a",
            Settings = new TenantSettings { TenantId = tenantId, MaxAdmins = 10 },
        };
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);

        var brandingAdmin = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantId)
            .WithId(adminId)
            .WithPermissions("tenant_settings.update");
        var updateTenantSettings = new UpdateCurrentTenantSettingsCommandHandler(
            tenantRepo,
            customRepo,
            brandingAdmin,
            uow,
            localizer
        );

        var crossScopeSecurityRes = await updateTenantSettings.Handle(
            new UpdateCurrentTenantSettingsCommand(
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                Require2FA: true,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null
            ),
            CancellationToken.None
        );
        crossScopeSecurityRes.IsFailure.Should().BeTrue();
        crossScopeSecurityRes.Error.Code.Should().Be("Identity.SecurityPolicyMutationForbidden");

        var crossScopeQuotaRes = await updateTenantSettings.Handle(
            new UpdateCurrentTenantSettingsCommand(
                MaxAdmins: 999,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null
            ),
            CancellationToken.None
        );
        crossScopeQuotaRes.IsFailure.Should().BeTrue();
        crossScopeQuotaRes.Error.Code.Should().Be(ErrorCodes.Forbidden);

        // 4. Security policy endpoint refuses branding-only admin (missing tenant_security_policy.update)
        var updateSecPolicy = new UpdateCurrentTenantSecurityPolicyCommandHandler(
            tenantRepo,
            brandingAdmin,
            uow,
            localizer
        );
        var forbiddenSecRes = await updateSecPolicy.Handle(
            new UpdateCurrentTenantSecurityPolicyCommand(Require2FA: true),
            CancellationToken.None
        );
        forbiddenSecRes.IsFailure.Should().BeTrue();
        forbiddenSecRes.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public void TypedPreferenceValidatorsAndStrictJsonDeserialization_ShouldRejectRetiredOrInvalidPayloads()
    {
        var prefValidator = new UpdateAccountPreferencesCommandValidator();

        // 3-step UX-DEC-07-G InterfaceDensity supported cleanly
        foreach (var validDensity in new[] { "compact", "default", "comfortable" })
        {
            prefValidator
                .Validate(
                    new UpdateAccountPreferencesCommand(
                        new UpdateAccountPreferencesRequest(
                            ThemeMode: "system",
                            InterfaceDensity: validDensity,
                            LanguageCode: "ar",
                            NumeralSystem: "arab",
                            CalendarSystem: "dual",
                            FirstDayOfWeek: "saturday"
                        )
                    )
                )
                .IsValid.Should()
                .BeTrue();
        }

        // Reject invalid theme/density/accent/CSS injection
        prefValidator
            .Validate(
                new UpdateAccountPreferencesCommand(
                    new UpdateAccountPreferencesRequest(ThemeMode: "neon-cyberpunk")
                )
            )
            .IsValid.Should()
            .BeFalse();
        prefValidator
            .Validate(
                new UpdateAccountPreferencesCommand(
                    new UpdateAccountPreferencesRequest(InterfaceDensity: "ultra-glass")
                )
            )
            .IsValid.Should()
            .BeFalse();
        prefValidator
            .Validate(
                new UpdateAccountPreferencesCommand(
                    new UpdateAccountPreferencesRequest(AccentHue: "url(javascript:alert(1))")
                )
            )
            .IsValid.Should()
            .BeFalse();
        prefValidator
            .Validate(
                new UpdateAccountPreferencesCommand(
                    new UpdateAccountPreferencesRequest(
                        Hotkeys:
                        [
                            new AccountHotkeyItemDto("k1", "<script>alert(1)</script>", "Ctrl+K"),
                        ]
                    )
                )
            )
            .IsValid.Should()
            .BeFalse();

        // Patch validator enforces Amendment A capability bounds (expanded_row/split_view forbidden for editMode)
        var patchValidator = new PatchAccountRecordDisplayPreferencesCommandValidator();
        patchValidator
            .Validate(
                new PatchAccountRecordDisplayPreferencesCommand(
                    new PatchAccountRecordDisplayPreferencesRequest(GlobalEditMode: "expanded_row")
                )
            )
            .IsValid.Should()
            .BeFalse();
        patchValidator
            .Validate(
                new PatchAccountRecordDisplayPreferencesCommand(
                    new PatchAccountRecordDisplayPreferencesRequest(GlobalEditMode: "split_view")
                )
            )
            .IsValid.Should()
            .BeFalse();
        patchValidator
            .Validate(
                new PatchAccountRecordDisplayPreferencesCommand(
                    new PatchAccountRecordDisplayPreferencesRequest(
                        RegistryKey: "../etc/passwd",
                        RegistryViewMode: "side_sheet"
                    )
                )
            )
            .IsValid.Should()
            .BeFalse();

        // Strict JSON deserialization rejects unknown/retired cosmetic skin keys
        var retiredPayload =
            """{"globalViewMode":"side_sheet","cardStyle":"glass","customCss":"body{display:none}"}""";
        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<PatchAccountRecordDisplayPreferencesRequest>(
                retiredPayload,
                new JsonSerializerOptions(JsonSerializerDefaults.Web)
            )
        );

        // Blank/whitespace registry & global modes are rejected (not silently cleared)
        patchValidator
            .Validate(
                new PatchAccountRecordDisplayPreferencesCommand(
                    new PatchAccountRecordDisplayPreferencesRequest(
                        RegistryKey: "crm.leads",
                        RegistryViewMode: " "
                    )
                )
            )
            .IsValid.Should()
            .BeFalse();
        patchValidator
            .Validate(
                new PatchAccountRecordDisplayPreferencesCommand(
                    new PatchAccountRecordDisplayPreferencesRequest(
                        RegistryKey: "crm.leads",
                        RegistryEditMode: ""
                    )
                )
            )
            .IsValid.Should()
            .BeFalse();
        patchValidator
            .Validate(
                new PatchAccountRecordDisplayPreferencesCommand(
                    new PatchAccountRecordDisplayPreferencesRequest(GlobalViewMode: "   ")
                )
            )
            .IsValid.Should()
            .BeFalse();
        patchValidator
            .Validate(
                new PatchAccountRecordDisplayPreferencesCommand(
                    new PatchAccountRecordDisplayPreferencesRequest(
                        RegistryKey: "crm.leads",
                        RegistryViewMode: "inherit"
                    )
                )
            )
            .IsValid.Should()
            .BeTrue();
    }

    [Fact]
    public async Task PutAccountPreferences_WithRecordDisplay_ShouldRequireRowVersionOnExistingRow_WhilePreservingLegacyOmit()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var currentUser = FakeCurrentUser.Authenticated().ForTenant(tenantId).WithId(adminId);

        var existingPref = new UserPreference
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TenantId = tenantId,
            ThemeMode = "dark",
            RecordDisplayPreferencesJson =
                $$$"""{"{{{tenantId:D}}}":{"globalViewMode":"side_sheet","globalEditMode":"dialog","registries":{"crm.leads":{"viewMode":"split_view"}},"updatedAtUtc":"2026-12-18T00:00:00Z"}}""",
        };
        existingPref.AdvanceRowVersion();
        var originalJson = existingPref.RecordDisplayPreferencesJson;

        var sovereignRepo = Substitute.For<ISovereignAccountRepository>();
        sovereignRepo
            .GetPreferenceReadOnlyAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(existingPref);
        sovereignRepo
            .GetOrCreatePreferenceAsync(adminId, Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(existingPref);
        sovereignRepo
            .GetOrCreatePreferenceTrackedAsync(
                adminId,
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((existingPref, true));

        var uow = Substitute.For<IIdentityUnitOfWork>();
        var localizer = CreateLocalizer();
        var getHandler = new GetAccountPreferencesQueryHandler(
            currentUser,
            sovereignRepo,
            localizer
        );
        var sender = Substitute.For<ISender>();
        sender
            .Send(Arg.Any<GetAccountPreferencesQuery>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                getHandler.Handle(ci.Arg<GetAccountPreferencesQuery>(), CancellationToken.None)
            );

        var putHandler = new UpdateAccountPreferencesCommandHandler(
            currentUser,
            sovereignRepo,
            uow,
            sender,
            localizer
        );

        var incomingDisplay = new AccountRecordDisplayPreferencesDto(
            new RecordDisplayGlobalPreferenceDto("full_page", "full_page"),
            new Dictionary<string, RecordDisplayRegistryOverrideDto>()
        );

        // 1. PUT with RecordDisplay and missing RowVersion -> 409 Conflict, existing row untouched
        var missingTokenRes = await putHandler.Handle(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(RecordDisplay: incomingDisplay)
            ),
            CancellationToken.None
        );
        missingTokenRes.IsFailure.Should().BeTrue();
        missingTokenRes.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        existingPref.RecordDisplayPreferencesJson.Should().Be(originalJson);

        // 2. PUT with RecordDisplay and matching RowVersion -> succeeds
        var validTokenRes = await putHandler.Handle(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(RecordDisplay: incomingDisplay)
                {
                    RowVersion = existingPref.RowVersion,
                }
            ),
            CancellationToken.None
        );
        validTokenRes.IsSuccess.Should().BeTrue();
        validTokenRes.Value.RecordDisplay!.Global.ViewMode.Should().Be("full_page");

        // 3. Legacy PUT without RecordDisplay and without RowVersion -> still succeeds
        var legacyRes = await putHandler.Handle(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(ThemeMode: "light")
            ),
            CancellationToken.None
        );
        legacyRes.IsSuccess.Should().BeTrue();
        legacyRes.Value.ThemeMode.Should().Be("light");
    }

    [Fact]
    public async Task PatchRecordDisplayPreferences_ShouldReturn409OnTrackedExistingRowWithoutToken_AndOnFirstInsertUniqueRace()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var currentUser = FakeCurrentUser.Authenticated().ForTenant(tenantId).WithId(adminId);
        var localizer = CreateLocalizer();
        var sender = Substitute.For<ISender>();

        // 1. Tracked lookup discovers an already-persisted row (TOCTOU closed) without RowVersion -> 409 Conflict
        var existingRow = new UserPreference
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TenantId = tenantId,
        };
        existingRow.AdvanceRowVersion();

        var repoToctou = Substitute.For<ISovereignAccountRepository>();
        repoToctou
            .GetOrCreatePreferenceTrackedAsync(
                adminId,
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((existingRow, true));
        var uowToctou = Substitute.For<IIdentityUnitOfWork>();

        var toctouHandler = new PatchAccountRecordDisplayPreferencesCommandHandler(
            currentUser,
            repoToctou,
            uowToctou,
            sender,
            localizer
        );
        var toctouRes = await toctouHandler.Handle(
            new PatchAccountRecordDisplayPreferencesCommand(
                new PatchAccountRecordDisplayPreferencesRequest(GlobalViewMode: "side_sheet")
            ),
            CancellationToken.None
        );
        toctouRes.IsFailure.Should().BeTrue();
        toctouRes.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        existingRow.RecordDisplayPreferencesJson.Should().BeNull();
        await uowToctou.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        // 2. Concurrent first-insert unique constraint DbUpdateException -> mapped to 409 ConcurrencyConflict
        var stagedRow = new UserPreference
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TenantId = tenantId,
        };
        var repoRace = Substitute.For<ISovereignAccountRepository>();
        repoRace
            .GetOrCreatePreferenceTrackedAsync(
                adminId,
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((stagedRow, false));
        var uowRace = Substitute.For<IIdentityUnitOfWork>();
        uowRace
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns<Task<int>>(_ =>
                throw new DbUpdateException(
                    "An error occurred while saving the entity changes.",
                    new InvalidOperationException(
                        "SQLite Error 19: 'UNIQUE constraint failed: AdminPreferences.AdminId'."
                    )
                )
            );

        var raceHandler = new PatchAccountRecordDisplayPreferencesCommandHandler(
            currentUser,
            repoRace,
            uowRace,
            sender,
            localizer
        );
        var raceRes = await raceHandler.Handle(
            new PatchAccountRecordDisplayPreferencesCommand(
                new PatchAccountRecordDisplayPreferencesRequest(GlobalViewMode: "side_sheet")
            ),
            CancellationToken.None
        );
        raceRes.IsFailure.Should().BeTrue();
        raceRes.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
    }
}
