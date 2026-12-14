using System.Collections.Concurrent;
using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Domain.Events;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.Outbox;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Application.Commands.DashboardPreset;
using Identity.Application.Commands.Menu;
using Identity.Application.Commands.Tenant;
using Identity.Application.Commands.Theme;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Queries.Menu;
using Identity.Application.Queries.Tenant;
using Identity.Application.Validation;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using TestCommon.Authorization;

namespace Identity.Application.Tests.Security;

/// <summary>
/// End-to-end write-fence, optimistic-concurrency, outbox audit atomicity, menu lifecycle,
/// sanitization, and seeding rollout tests for SCRIPE-805 PR #219 remediation.
/// Exercises real <see cref="SqlServerIdentityDbContext"/> over SQLite with
/// <see cref="TenantWriteGuardInterceptor"/> in <see cref="RlsEnforcementMode.Enforce"/> mode.
/// </summary>
public sealed class CustomizationWriteFenceAndHardeningTests
{
    private sealed class EnforcedSqliteHarness : IAsyncDisposable
    {
        public SqliteConnection Connection { get; }
        public SqlServerIdentityDbContext SeedContext { get; }

        public EnforcedSqliteHarness(
            SqliteConnection connection,
            SqlServerIdentityDbContext seedContext
        )
        {
            Connection = connection;
            SeedContext = seedContext;
        }

        public SqlServerIdentityDbContext CreateEnforcedContext(ICurrentUser currentUser)
        {
            var rlsElevation = new RlsElevationScope();
            var accessor = new RlsSessionContextAccessor(currentUser, rlsElevation);
            var interceptor = new TenantWriteGuardInterceptor(
                accessor,
                Microsoft.Extensions.Options.Options.Create(
                    new RowLevelSecurityOptions
                    {
                        Enabled = true,
                        EnforcementMode = RlsEnforcementMode.Enforce,
                        VerifyRuntimeRoleOnStartup = false,
                    }
                ),
                NullLogger<TenantWriteGuardInterceptor>.Instance
            );

            var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
                .UseSqlite(Connection)
                .AddInterceptors(interceptor)
                .Options;

            return new SqlServerIdentityDbContext(
                options,
                new DatabaseOptions { Provider = "SqlServer" },
                currentUser
            );
        }

        public async ValueTask DisposeAsync()
        {
            await SeedContext.DisposeAsync();
            await Connection.DisposeAsync();
        }
    }

    private static async Task<EnforcedSqliteHarness> CreateHarnessAsync()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();
        var seedOptions = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .Options;
        var seedCtx = new SqlServerIdentityDbContext(
            seedOptions,
            new DatabaseOptions { Provider = "SqlServer" },
            FakeCurrentUser.SystemProtectedAdmin().WithId(Guid.NewGuid())
        );
        await seedCtx.Database.EnsureCreatedAsync();
        return new EnforcedSqliteHarness(conn, seedCtx);
    }

    private static ILocalizer CreateLocalizer()
    {
        var loc = Substitute.For<ILocalizer>();
        loc[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        loc[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.Arg<string>());
        loc.NotFound(Arg.Any<string>()).Returns(ci => $"notFound:{ci.Arg<string>()}");
        loc.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());
        return loc;
    }

    private static IIdEncryptionService CreatePassthroughEncryption()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString("N"));
        enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci => Guid.TryParse(ci.Arg<string>(), out var g) ? g : null);
        return enc;
    }

    private static EffectiveSecurityPolicyDto CreateDefaultEffectivePolicy(Guid? tenantId) =>
        new(
            tenantId,
            new PasswordPolicyDto(8, 128, true, true, true, false, 90, 3, false),
            new LockoutPolicyDto(5, 15),
            new MfaPolicyDto(false),
            new SessionPolicyDto(60, 7, 30, null),
            new VerificationPolicyDto(15, 60, 3, 1, 5, 15)
        );

    private static Permission CreatePermission(
        string resource,
        string action,
        bool platformOnly = false
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            Resource = resource,
            Action = action,
            DefaultScope = platformOnly ? "all_tenants" : "own_tenant",
            PlatformOnly = platformOnly,
            RequiredModule = "Identity",
            IsActive = true,
        };

    // ── Verify #1-#4 + Arch #2/#3: Real EF + Enforced TenantWriteGuardInterceptor ──

    [Fact]
    public async Task SecurityPolicyUpdate_ForCurrentTenantAndDelegatedPlatformAdmin_EnforcesWriteGuard_AndStagesTargetAuditOutbox()
    {
        await using var harness = await CreateHarnessAsync();
        var tenantId = Guid.NewGuid();
        var tenantAdminId = Guid.NewGuid();
        var delegatedAdminId = Guid.NewGuid();

        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Ahly Club",
            Code = "AHLY",
            IsActive = true,
            Settings = new TenantSettings { TenantId = tenantId, PasswordMinLength = 8 },
        };
        harness.SeedContext.Tenants.Add(tenant);
        await harness.SeedContext.SaveChangesAsync();
        var initialTenantRv = (
            await harness
                .SeedContext.Tenants.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleAsync(t => t.Id == tenantId)
        ).RowVersion!.ToArray();
        harness.SeedContext.ChangeTracker.Clear();

        var auditService = Substitute.For<IAuditService>();
        auditService
            .WriteCommittedEntityChangeAsync(Arg.Any<AuditLog>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        // 1. Verify #1: Own-tenant security policy admin succeeds without modifying fenced Tenant entity
        var ownTenantCaller = FakeCurrentUser
            .Authenticated()
            .WithId(tenantAdminId)
            .ForTenant(tenantId)
            .WithPermissions("tenant_security_policy.update");

        await using (var ownDb = harness.CreateEnforcedContext(ownTenantCaller))
        {
            var handler = new UpdateCurrentTenantSecurityPolicyCommandHandler(
                new TenantRepository(ownDb),
                ownTenantCaller,
                new IdentityUnitOfWork(ownDb),
                CreateLocalizer(),
                auditService: auditService,
                customizationRepository: new CustomizationRepository(ownDb),
                rlsElevation: new RlsElevationScope()
            );

            var currentRv = (
                await ownDb.TenantSettings.AsNoTracking().SingleAsync(s => s.TenantId == tenantId)
            ).RowVersion;
            var res = await handler.Handle(
                new UpdateCurrentTenantSecurityPolicyCommand(
                    PasswordMinLength: 12,
                    RowVersion: currentRv
                ),
                CancellationToken.None
            );
            res.IsSuccess.Should().BeTrue();
        }

        // 2. Verify #1 + #4907514654 + Arch #2/#3: Delegated non-protected platform admin elevates write + stamps target TenantId in Outbox/Audit
        var delegatedCaller = FakeCurrentUser
            .Authenticated()
            .WithId(delegatedAdminId)
            .WithPermissions("tenant_security_policy.update");
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync(
                "tenant_security_policy.update",
                Arg.Any<CancellationToken>()
            )
            .Returns([tenantId]);

        await using (var delegatedDb = harness.CreateEnforcedContext(delegatedCaller))
        {
            var latestRv = (
                await delegatedDb
                    .TenantSettings.IgnoreQueryFilters()
                    .AsNoTracking()
                    .SingleAsync(s => s.TenantId == tenantId)
            ).RowVersion;

            var handler = new UpdateTenantSecurityPolicyCommandHandler(
                new TenantRepository(delegatedDb),
                dataScope,
                new IdentityUnitOfWork(delegatedDb),
                delegatedCaller,
                CreateLocalizer(),
                auditService: auditService,
                customizationRepository: new CustomizationRepository(delegatedDb),
                rlsElevation: new RlsElevationScope()
            );

            var res = await handler.Handle(
                new UpdateTenantSecurityPolicyCommand(
                    tenantId,
                    PasswordExpiryDays: 45,
                    RowVersion: latestRv
                ),
                CancellationToken.None
            );
            res.IsSuccess.Should().BeTrue();
        }

        // Verify persisted settings, unchanged Tenant RowVersion, and target-tenant Outbox audit events
        var persistedTenant = await harness
            .SeedContext.Tenants.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(t => t.Id == tenantId);
        persistedTenant.RowVersion.Should().Equal(initialTenantRv);

        var persistedSettings = await harness
            .SeedContext.TenantSettings.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(s => s.TenantId == tenantId);
        persistedSettings.PasswordMinLength.Should().Be(12);
        persistedSettings.PasswordExpiryDays.Should().Be(45);

        var outboxEvents = await harness
            .SeedContext.Set<OutboxMessage>()
            .AsNoTracking()
            .Where(o => o.Type.Contains(nameof(EntityChangeAuditCommittedEvent)))
            .ToListAsync();
        outboxEvents.Should().HaveCount(2);
        outboxEvents
            .All(o =>
                o.Content.Contains(tenantId.ToString("D"), StringComparison.OrdinalIgnoreCase)
            )
            .Should()
            .BeTrue();

        await auditService
            .Received(2)
            .WriteCommittedEntityChangeAsync(
                Arg.Is<AuditLog>(a => a.TenantId == tenantId && a.EntityType == "TenantSettings"),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task BrandingSafeModeAndDashboardPreset_EnforcedWriteGuard_SucceedEndToEnd_AndInsertMissingSettingsWithRowVersion()
    {
        await using var harness = await CreateHarnessAsync();
        var tenantId = Guid.NewGuid();
        var tenantAdminId = Guid.NewGuid();
        var sysAdminId = Guid.NewGuid();
        var idEnc = CreatePassthroughEncryption();

        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Zamalek SC",
            Code = "ZSC",
            IsActive = true,
            Settings = null,
        };
        var preset = new DashboardPreset
        {
            Id = Guid.NewGuid(),
            Name = "Clean Corporate",
            Slug = "clean-corporate",
            ThemeDataJson = """{"colorTheme":"blue","colorThemeCustomized":true}""",
            TenantId = tenantId,
            CreatedByAdminId = tenantAdminId,
            IsActive = true,
        };
        harness.SeedContext.Tenants.Add(tenant);
        harness.SeedContext.Admins.AddRange(
            new Admin
            {
                Id = tenantAdminId,
                TenantId = tenantId,
                Username = "zsc_admin",
                Email = "zsc@test.local",
                PasswordHash = "H",
                IsActive = true,
            },
            new Admin
            {
                Id = sysAdminId,
                TenantId = null,
                Username = "sys_admin",
                Email = "sys@test.local",
                PasswordHash = "H",
                IsActive = true,
            }
        );
        harness.SeedContext.DashboardPresets.Add(preset);
        await harness.SeedContext.SaveChangesAsync();
        harness.SeedContext.ChangeTracker.Clear();

        var tenantCaller = FakeCurrentUser
            .Authenticated()
            .WithId(tenantAdminId)
            .ForTenant(tenantId)
            .WithPermissions("tenant_settings.update");

        // Verify #2 + #4907314040 + #4907314023: UpdateCurrentTenantSettings creates missing TenantSettings + non-null RowVersion, then PublishTenantBranding publishes cleanly without touching Tenant
        await using (var db = harness.CreateEnforcedContext(tenantCaller))
        {
            var tenantRepo = new TenantRepository(db);
            var customRepo = new CustomizationRepository(db);
            var uow = new IdentityUnitOfWork(db);

            var updateRes = await new UpdateCurrentTenantSettingsCommandHandler(
                tenantRepo,
                customRepo,
                tenantCaller,
                uow,
                CreateLocalizer()
            ).Handle(
                new UpdateCurrentTenantSettingsCommand(
                    CompanyName: "Zamalek Club",
                    DraftBrandingJson: """{"primary":"#0055AA"}"""
                ),
                CancellationToken.None
            );
            updateRes.IsSuccess.Should().BeTrue();

            var currentVersion = (
                await db.TenantSettings.AsNoTracking().SingleAsync(s => s.TenantId == tenantId)
            ).SettingsVersion;

            var publishRes = await new PublishTenantBrandingCommandHandler(
                tenantRepo,
                customRepo,
                uow,
                tenantCaller,
                CreateLocalizer()
            ).Handle(
                new PublishTenantBrandingCommand(ExpectedVersion: currentVersion),
                CancellationToken.None
            );
            publishRes.IsSuccess.Should().BeTrue();
        }

        // #4907314023: Pre-existing legacy DraftBrandingJson with empty customCss:"" strips cleanly on publish
        await harness
            .SeedContext.TenantSettings.IgnoreQueryFilters()
            .Where(s => s.TenantId == tenantId)
            .ExecuteUpdateAsync(s =>
                s.SetProperty(x => x.DraftBrandingJson, """{"primary":"#112233","customCss":""}""")
            );
        await using (var legacyPubDb = harness.CreateEnforcedContext(tenantCaller))
        {
            var currentVersion = (
                await legacyPubDb
                    .TenantSettings.AsNoTracking()
                    .SingleAsync(s => s.TenantId == tenantId)
            ).SettingsVersion;
            var legacyPublishRes = await new PublishTenantBrandingCommandHandler(
                new TenantRepository(legacyPubDb),
                new CustomizationRepository(legacyPubDb),
                new IdentityUnitOfWork(legacyPubDb),
                tenantCaller,
                CreateLocalizer()
            ).Handle(
                new PublishTenantBrandingCommand(ExpectedVersion: currentVersion),
                CancellationToken.None
            );
            legacyPublishRes.IsSuccess.Should().BeTrue();
        }

        // #4907314040: Query handler exposes TenantSettings.RowVersion, not Tenant.RowVersion
        var secPolicySvc = Substitute.For<ISecurityPolicyService>();
        secPolicySvc
            .GetEffectivePolicyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(CreateDefaultEffectivePolicy(tenantId));

        await using (var qDb = harness.CreateEnforcedContext(tenantCaller))
        {
            var expectedSettingsRv = (
                await qDb.TenantSettings.AsNoTracking().SingleAsync(s => s.TenantId == tenantId)
            ).RowVersion;
            expectedSettingsRv.Should().NotBeNullOrEmpty();

            var qRes = await new GetCurrentTenantSettingsQueryHandler(
                new TenantRepository(qDb),
                new CustomizationRepository(qDb),
                secPolicySvc,
                tenantCaller,
                CreateLocalizer()
            ).Handle(new GetCurrentTenantSettingsQuery(), CancellationToken.None);

            qRes.IsSuccess.Should().BeTrue();
            qRes.Value!.RowVersion.Should().Equal(expectedSettingsRv!);
            qRes.Value.LoginBrandingJson.Should().NotContain("customCss");
        }

        // Verify #4: ApplyDashboardPreset succeeds with enforced write guard
        await using (var presetDb = harness.CreateEnforcedContext(tenantCaller))
        {
            var applyRes = await new ApplyDashboardPresetCommandHandler(
                new CustomizationRepository(presetDb),
                new TenantRepository(presetDb),
                idEnc,
                new IdentityUnitOfWork(presetDb),
                tenantCaller,
                CreateLocalizer()
            ).Handle(
                new ApplyDashboardPresetCommand(idEnc.Encrypt(preset.Id)),
                CancellationToken.None
            );
            applyRes.IsSuccess.Should().BeTrue();
        }

        // Verify #3: ToggleSafeMode succeeds with IRlsElevationScope under enforced write guard
        var platformAdmin = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithId(sysAdminId)
            .WithPermissions("system_settings.update");
        await using (var safeDb = harness.CreateEnforcedContext(platformAdmin))
        {
            var safeRes = await new ToggleSafeModeCommandHandler(
                new TenantRepository(safeDb),
                new CustomizationRepository(safeDb),
                idEnc,
                new IdentityUnitOfWork(safeDb),
                platformAdmin,
                CreateLocalizer(),
                new RlsElevationScope()
            ).Handle(
                new ToggleSafeModeCommand(idEnc.Encrypt(tenantId), Enable: true),
                CancellationToken.None
            );
            safeRes.IsSuccess.Should().BeTrue();
        }

        var finalSettings = await harness
            .SeedContext.TenantSettings.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(s => s.TenantId == tenantId);
        finalSettings.IsSafeMode.Should().BeTrue();
        finalSettings.SettingsVersion.Should().BeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public async Task LegacyNullRowVersion_FailsClosedOnPolicyUpdate_AndBackfillSeederRepairsIdempotently()
    {
        await using var harness = await CreateHarnessAsync();
        var tenantId = Guid.NewGuid();
        var themeId = Guid.NewGuid();

        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Legacy Club",
            Code = "LEG",
            IsActive = true,
            Settings = new TenantSettings { TenantId = tenantId, PasswordMinLength = 8 },
        };
        var legacyTheme = new LoginTheme
        {
            Id = themeId,
            Name = "Legacy Default",
            Slug = "legacy-default",
            IsSystem = true,
            IsActive = true,
            ThemeDataJson = """{"colors":{"primary":"#112233"},"customCss":""}""",
        };
        harness.SeedContext.Tenants.Add(tenant);
        harness.SeedContext.LoginThemes.Add(legacyTheme);
        await harness.SeedContext.SaveChangesAsync();

        await harness
            .SeedContext.TenantSettings.IgnoreQueryFilters()
            .Where(s => s.TenantId == tenantId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RowVersion, (byte[]?)null));
        await harness
            .SeedContext.Tenants.IgnoreQueryFilters()
            .Where(t => t.Id == tenantId)
            .ExecuteUpdateAsync(t => t.SetProperty(x => x.RowVersion, (byte[]?)null));
        harness.SeedContext.ChangeTracker.Clear();

        // Arch #4: Fail-closed when stored RowVersion is null
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(Guid.NewGuid())
            .ForTenant(tenantId)
            .WithPermissions("tenant_security_policy.update");
        await using (var failDb = harness.CreateEnforcedContext(caller))
        {
            var handler = new UpdateCurrentTenantSecurityPolicyCommandHandler(
                new TenantRepository(failDb),
                caller,
                new IdentityUnitOfWork(failDb),
                CreateLocalizer(),
                rlsElevation: new RlsElevationScope()
            );
            var conflictRes = await handler.Handle(
                new UpdateCurrentTenantSecurityPolicyCommand(
                    PasswordMinLength: 14,
                    RowVersion: Guid.NewGuid().ToByteArray()
                ),
                CancellationToken.None
            );
            conflictRes.IsFailure.Should().BeTrue();
            conflictRes.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        }

        // Backfill seeder runs twice idempotently: fixes null RowVersions + strips empty customCss from built-in LoginTheme
        using (SeedingScope.Begin())
        {
            await IdentityTenantBackfillSeeder.EnsureAsync(
                harness.SeedContext,
                NullLogger.Instance,
                CancellationToken.None
            );
            var afterFirstSettingsRv = (
                await harness
                    .SeedContext.TenantSettings.IgnoreQueryFilters()
                    .AsNoTracking()
                    .SingleAsync(s => s.TenantId == tenantId)
            ).RowVersion!;
            afterFirstSettingsRv.Should().NotBeNullOrEmpty();

            await IdentityTenantBackfillSeeder.EnsureAsync(
                harness.SeedContext,
                NullLogger.Instance,
                CancellationToken.None
            );
            var afterSecondSettingsRv = (
                await harness
                    .SeedContext.TenantSettings.IgnoreQueryFilters()
                    .AsNoTracking()
                    .SingleAsync(s => s.TenantId == tenantId)
            ).RowVersion!;
            afterSecondSettingsRv.Should().Equal(afterFirstSettingsRv);
        }

        var repairedTenant = await harness
            .SeedContext.Tenants.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(t => t.Id == tenantId);
        repairedTenant.RowVersion.Should().NotBeNullOrEmpty();

        var repairedTheme = await harness
            .SeedContext.LoginThemes.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(t => t.Id == themeId);
        repairedTheme.ThemeDataJson.Should().NotContain("customCss");
    }

    [Fact]
    public async Task LegacyUnscopedMenuOverride_OwnerCanDelete_AndInTenantSaveRetiresLegacyAtomically()
    {
        await using var harness = await CreateHarnessAsync();
        var tenantId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var wsId = Guid.NewGuid();
        var itemAId = Guid.NewGuid();
        var itemBId = Guid.NewGuid();
        var legacyAId = Guid.NewGuid();
        var legacyBId = Guid.NewGuid();

        harness.SeedContext.Workspaces.Add(
            new Workspace
            {
                Id = wsId,
                Key = "crm",
                NameEn = "CRM",
                NameAr = "إدارة العملاء",
                SortOrder = 1,
                IsActive = true,
            }
        );
        harness.SeedContext.MenuItems.AddRange(
            new MenuItem
            {
                Id = itemAId,
                WorkspaceId = wsId,
                Slug = "crm-a",
                NameEn = "A",
                NameAr = "أ",
                Order = 1,
                IsActive = true,
            },
            new MenuItem
            {
                Id = itemBId,
                WorkspaceId = wsId,
                Slug = "crm-b",
                NameEn = "B",
                NameAr = "ب",
                Order = 2,
                IsActive = true,
            }
        );
        harness.SeedContext.TenantMenuOverrides.AddRange(
            new TenantMenuOverride
            {
                Id = legacyAId,
                MenuItemId = itemAId,
                Scope = MenuOverrideScope.User,
                TenantId = null,
                AdminId = ownerId,
                NameEnOverride = "Old A",
            },
            new TenantMenuOverride
            {
                Id = legacyBId,
                MenuItemId = itemBId,
                Scope = MenuOverrideScope.User,
                TenantId = null,
                AdminId = ownerId,
                NameEnOverride = "Old B",
            }
        );
        await harness.SeedContext.SaveChangesAsync();
        harness.SeedContext.ChangeTracker.Clear();

        // Non-owner cannot delete legacy personal override
        var otherCaller = FakeCurrentUser
            .Authenticated()
            .WithId(otherUserId)
            .ForTenant(tenantId)
            .WithPermissions("menus.customize");
        await using (var otherDb = harness.CreateEnforcedContext(otherCaller))
        {
            var denyRes = await new DeleteMenuOverrideCommandHandler(
                new TenantMenuOverrideRepository(otherDb),
                otherCaller,
                new IdentityUnitOfWork(otherDb),
                CreateLocalizer(),
                rlsElevation: new RlsElevationScope()
            ).Handle(new DeleteMenuOverrideCommand(legacyAId), CancellationToken.None);
            denyRes.IsFailure.Should().BeTrue();
        }

        // Owner deletes legacy A cleanly under Enforced WriteGuard via IRlsElevationScope
        var ownerCaller = FakeCurrentUser
            .Authenticated()
            .WithId(ownerId)
            .ForTenant(tenantId)
            .WithPermissions("menus.customize");
        await using (var deleteDb = harness.CreateEnforcedContext(ownerCaller))
        {
            var delRes = await new DeleteMenuOverrideCommandHandler(
                new TenantMenuOverrideRepository(deleteDb),
                ownerCaller,
                new IdentityUnitOfWork(deleteDb),
                CreateLocalizer(),
                rlsElevation: new RlsElevationScope()
            ).Handle(new DeleteMenuOverrideCommand(legacyAId), CancellationToken.None);
            delRes.IsSuccess.Should().BeTrue();
        }

        var legacyAAfter = await harness
            .SeedContext.TenantMenuOverrides.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(o => o.Id == legacyAId);
        legacyAAfter.IsDeleted.Should().BeTrue();

        // In-tenant save on item B retires active legacy unscoped row and persists new tenant-scoped override
        await using (var saveDb = harness.CreateEnforcedContext(ownerCaller))
        {
            var saveRes = await new SaveMenuOverrideCommandHandler(
                new TenantMenuOverrideRepository(saveDb),
                new MenuItemRepository(saveDb),
                ownerCaller,
                new IdentityUnitOfWork(saveDb),
                CreateLocalizer(),
                rlsElevation: new RlsElevationScope()
            ).Handle(
                new SaveMenuOverrideCommand(
                    itemBId,
                    MenuOverrideScope.User,
                    "New B",
                    null,
                    null,
                    null,
                    false
                ),
                CancellationToken.None
            );
            saveRes.IsSuccess.Should().BeTrue();
        }

        var allB = await harness
            .SeedContext.TenantMenuOverrides.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(o => o.MenuItemId == itemBId)
            .ToListAsync();
        allB.Single(o => o.Id == legacyBId).IsDeleted.Should().BeTrue();
        allB.Single(o => o.Id != legacyBId && !o.IsDeleted).TenantId.Should().Be(tenantId);
    }

    // ── Dashboard Preset Quota Lock (#4907313957) & Bounded Slug (#4907313961) ──

    [Fact]
    public async Task SaveDashboardPreset_ConcurrentRequests_AreSerializedByQuotaLock_AndSlugNeverExceeds100Chars()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(adminId)
            .ForTenant(tenantId)
            .WithPermissions("tenant_settings.update");

        var savedPresets = new ConcurrentBag<DashboardPreset>();
        var customRepo = Substitute.For<ICustomizationRepository>();
        var tenantRepo = Substitute.For<ITenantRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var featureChecker = Substitute.For<IFeatureChecker>();
        var distLock = Substitute.For<IDistributedLock>();
        var lockLease = Substitute.For<IAsyncDisposable>();

        featureChecker
            .IsEnabledAsync(
                tenantId,
                "Identity.DashboardBuilder.Presets.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        featureChecker
            .GetLimitAsync(
                tenantId,
                "Identity.DashboardBuilder.Presets.MaxSaved",
                Arg.Any<CancellationToken>()
            )
            .Returns(1);
        distLock
            .AcquireAsync(
                $"dashboard-preset:quota-lock:{tenantId:N}",
                Arg.Any<TimeSpan>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(lockLease);

        tenantRepo
            .GetByIdAsync(tenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = tenantId,
                    Name = "Race",
                    Code = "RACE",
                    Settings = new TenantSettings
                    {
                        TenantId = tenantId,
                        DashboardThemeJson = """{"colorTheme":"slate"}""",
                    },
                }
            );

        customRepo
            .CountTenantPresetsAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                await Task.Delay(25);
                return savedPresets.Count;
            });
        customRepo
            .AddDashboardPresetAsync(Arg.Any<DashboardPreset>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                savedPresets.Add(ci.Arg<DashboardPreset>());
                return Task.CompletedTask;
            });

        var handler = new SaveDashboardPresetCommandHandler(
            customRepo,
            tenantRepo,
            CreatePassthroughEncryption(),
            uow,
            caller,
            CreateLocalizer(),
            featureChecker,
            distLock
        );

        var longName = new string('A', 120) + " Super Long Enterprise Dashboard Preset Name";
        var tasks = new[]
        {
            handler.Handle(new SaveDashboardPresetCommand(longName), CancellationToken.None),
            handler.Handle(new SaveDashboardPresetCommand(longName), CancellationToken.None),
        };
        var results = await Task.WhenAll(tasks);

        results.Count(r => r.IsSuccess).Should().Be(1);
        results.Count(r => r.IsFailure && r.Error.Code == ErrorCodes.QuotaExceeded).Should().Be(1);
        savedPresets.Should().HaveCount(1);
        savedPresets.Single().Slug.Length.Should().BeLessThanOrEqualTo(100);
        await distLock
            .Received(2)
            .AcquireAsync(
                $"dashboard-preset:quota-lock:{tenantId:N}",
                Arg.Any<TimeSpan>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            );
    }

    // ── Menu Override Cycle Clear-Parent (#4907313964), Tenant AdminId (#4907313968), Order (#4907313974) ──

    [Fact]
    public async Task SaveMenuOverride_EnforcesNullAdminIdForTenantScope_DetectsCycleOnParentClear_AndResolvesDeterministically()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var itemA = new MenuItem
        {
            Id = Guid.NewGuid(),
            WorkspaceId = Guid.NewGuid(),
            Slug = "a",
            NameEn = "A",
            NameAr = "أ",
        };
        // Base definition: itemB's base parent is itemA, currently reparented elsewhere; clearing override restores B -> A.
        var otherRoot = new MenuItem
        {
            Id = Guid.NewGuid(),
            WorkspaceId = itemA.WorkspaceId,
            Slug = "root",
            NameEn = "R",
            NameAr = "ر",
        };
        var itemB = new MenuItem
        {
            Id = Guid.NewGuid(),
            WorkspaceId = itemA.WorkspaceId,
            Slug = "b",
            NameEn = "B",
            NameAr = "ب",
            ParentMenuItemId = itemA.Id,
        };

        var overrideA = new TenantMenuOverride
        {
            Id = Guid.NewGuid(),
            MenuItemId = itemA.Id,
            Scope = MenuOverrideScope.Tenant,
            TenantId = tenantId,
            ParentMenuItemIdOverride = itemB.Id,
        };
        var existingB = new TenantMenuOverride
        {
            Id = Guid.NewGuid(),
            MenuItemId = itemB.Id,
            Scope = MenuOverrideScope.Tenant,
            TenantId = tenantId,
            ParentMenuItemIdOverride = otherRoot.Id,
        };

        var menuRepo = Substitute.For<IMenuItemRepository>();
        menuRepo.GetByIdAsync(itemB.Id, Arg.Any<CancellationToken>()).Returns(itemB);
        menuRepo.GetAllActiveAsync(Arg.Any<CancellationToken>()).Returns([itemA, itemB, otherRoot]);

        var overrideRepo = Substitute.For<ITenantMenuOverrideRepository>();
        overrideRepo
            .GetResolvedOverridesAsync(null, tenantId, Arg.Any<CancellationToken>())
            .Returns([overrideA, existingB]);

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(adminId)
            .ForTenant(tenantId)
            .WithPermissions("menus.customize_tenant", "menus.customize");

        var handler = new SaveMenuOverrideCommandHandler(
            overrideRepo,
            menuRepo,
            caller,
            Substitute.For<IIdentityUnitOfWork>(),
            CreateLocalizer()
        );

        // #4907313964: Clearing ParentMenuItemIdOverride falls back to base parent itemA, forming cycle B -> A -> B
        var cycleRes = await handler.Handle(
            new SaveMenuOverrideCommand(
                itemB.Id,
                MenuOverrideScope.Tenant,
                "B",
                null,
                null,
                ParentMenuItemIdOverride: null,
                false
            ),
            CancellationToken.None
        );
        cycleRes.IsFailure.Should().BeTrue();
        cycleRes.Error.Code.Should().Be(ErrorCodes.ValidationFailed);

        // #4907313968: Saving Tenant scope for an item leaves AdminId == null
        var itemC = new MenuItem
        {
            Id = Guid.NewGuid(),
            WorkspaceId = itemA.WorkspaceId,
            Slug = "c",
            NameEn = "C",
            NameAr = "ج",
        };
        menuRepo.GetByIdAsync(itemC.Id, Arg.Any<CancellationToken>()).Returns(itemC);
        TenantMenuOverride? captured = null;
        await overrideRepo.AddAsync(
            Arg.Do<TenantMenuOverride>(o => captured = o),
            Arg.Any<CancellationToken>()
        );
        var okRes = await handler.Handle(
            new SaveMenuOverrideCommand(
                itemC.Id,
                MenuOverrideScope.Tenant,
                "Org C",
                null,
                null,
                null,
                false
            ),
            CancellationToken.None
        );
        okRes.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.AdminId.Should().BeNull();
        captured.TenantId.Should().Be(tenantId);

        // #4907313974: Deterministic precedence regardless of repo return ordering (User always wins over Tenant)
        var userOv = new TenantMenuOverride
        {
            Id = Guid.NewGuid(),
            MenuItemId = itemA.Id,
            Scope = MenuOverrideScope.User,
            TenantId = tenantId,
            AdminId = adminId,
            NameEnOverride = "Personal",
        };
        var tenantOv = new TenantMenuOverride
        {
            Id = Guid.NewGuid(),
            MenuItemId = itemA.Id,
            Scope = MenuOverrideScope.Tenant,
            TenantId = tenantId,
            NameEnOverride = "Org",
        };
        var firstOrder = MenuOverrideResolutionHelper.ResolveEffectiveByMenuItem([
            userOv,
            tenantOv,
        ]);
        var secondOrder = MenuOverrideResolutionHelper.ResolveEffectiveByMenuItem([
            tenantOv,
            userOv,
        ]);
        firstOrder[itemA.Id].NameEnOverride.Should().Be("Personal");
        secondOrder[itemA.Id].NameEnOverride.Should().Be("Personal");
    }

    // ── Merged SsoOnly Validation (#4907313979), SafeMode CompanyName (#4907314036/#4907314043), Rollback Exclude Preset (#4907514630) ──

    [Fact]
    public async Task SecurityPolicy_SsoOnlyCheck_SafeModeCompanyName_AndBrandingRollback_EnforceAllInvariants()
    {
        var tenantId = Guid.NewGuid();
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(Guid.NewGuid())
            .ForTenant(tenantId)
            .WithPermissions("tenant_security_policy.update");

        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Ahly Club",
            Code = "AHLY",
            IsActive = true,
            Settings = new TenantSettings
            {
                TenantId = tenantId,
                CompanyName = "Ahly Brand Name",
                IsSafeMode = true,
                AuthenticationMode = TenantAuthenticationMode.SsoOnly,
                IdentityProviderMode = "inherit",
            },
        };

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);
        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(tenant);
        var idpRepo = Substitute.For<IIdentityProviderRepository>();
        idpRepo
            .GetEnabledForAdminsAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([]);
        idpRepo
            .GetEnabledForUsersAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([]);

        // #4907313979: Existing SsoOnly + switching IdentityProviderMode to "custom" fails when no active tenant SSO provider exists
        var ssoFail = await new UpdateCurrentTenantSecurityPolicyCommandHandler(
            tenantRepo,
            caller,
            Substitute.For<IIdentityUnitOfWork>(),
            CreateLocalizer(),
            identityProviderRepository: idpRepo
        ).Handle(
            new UpdateCurrentTenantSecurityPolicyCommand(
                IdentityProviderMode: "custom",
                RowVersion: tenant.Settings.RowVersion
            ),
            CancellationToken.None
        );
        ssoFail.IsFailure.Should().BeTrue();
        ssoFail.Error.Code.Should().Be(ErrorCodes.ValidationFailed);

        // #4907314036 & #4907314043: SafeMode overrides CompanyName with platform DefaultCompanyName on both endpoints
        var customRepo = Substitute.For<ICustomizationRepository>();
        customRepo
            .GetSystemSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(new SystemSettings { DefaultCompanyName = "SCRIPE Platform" });
        var secPolicySvc = Substitute.For<ISecurityPolicyService>();
        secPolicySvc
            .GetEffectiveTenantSettingsAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(tenant.Settings);
        var config = new ConfigurationBuilder().Build();

        var currentBrandRes = await new GetCurrentTenantBrandingQueryHandler(
            tenantRepo,
            customRepo,
            secPolicySvc,
            CreatePassthroughEncryption(),
            config,
            caller
        ).Handle(new GetCurrentTenantBrandingQuery(), CancellationToken.None);
        currentBrandRes.IsSuccess.Should().BeTrue();
        currentBrandRes.Value!.CompanyName.Should().Be("SCRIPE Platform");

        tenantRepo.GetByCodeAsync("AHLY", Arg.Any<CancellationToken>()).Returns(tenant);
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);
        var domainRes = await new ResolveTenantByDomainQueryHandler(
            tenantRepo,
            Substitute.For<ITenantDomainRepository>(),
            customRepo,
            secPolicySvc,
            CreatePassthroughEncryption(),
            CreateLocalizer()
        ).Handle(new ResolveTenantByDomainQuery(Code: "AHLY"), CancellationToken.None);
        domainRes.IsSuccess.Should().BeTrue();
        domainRes.Value!.CompanyName.Should().Be("SCRIPE Platform");

        // #4907514630: RollbackTenantSettings rejects preset-apply audit log
        customRepo
            .GetAuditLogByVersionAsync(tenantId, 3, Arg.Any<CancellationToken>())
            .Returns(
                new SettingsAuditLog
                {
                    TenantId = tenantId,
                    VersionNumber = 3,
                    ChangeType = "preset-apply",
                }
            );
        var rbRes = await new RollbackTenantSettingsCommandHandler(
            tenantRepo,
            customRepo,
            Substitute.For<IIdentityUnitOfWork>(),
            caller,
            CreateLocalizer()
        ).Handle(new RollbackTenantSettingsCommand(3), CancellationToken.None);
        rbRes.IsFailure.Should().BeTrue();
        rbRes.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    // ── Sanitization & Validation (#4907313986/#4907314012/#4907314016/#4907314023/#4907314030/#4907314046) ──

    [Fact]
    public async Task SanitizersAndThemeApply_EnforcePostSerializationLength_ArrayCatalogs_SafeUrls_AndEmptyThemeRejection()
    {
        // #4907314046: Allow benign query param ?online=true while blocking markup/attribute XSS onerror=
        var safeUrlPayload =
            """{"loginLogoUrl":"https://cdn.example.com/logo.png?online=true&onboarded=1"}""";
        BrandingJsonSanitizer
            .ValidateAndSanitizeObjectJson(safeUrlPayload, "DraftBrandingJson", 5000)
            .IsValid.Should()
            .BeTrue();
        var evilHtmlAttr = """{"greeting":"<img src=x onerror=alert(1)>"}""";
        BrandingJsonSanitizer
            .ValidateAndSanitizeObjectJson(evilHtmlAttr, "DraftBrandingJson", 5000)
            .IsValid.Should()
            .BeFalse();

        // #4907314016: Raw length fits <= 50, serialized escapes '&' -> \u0026 expanding over 50
        var expandingPayload = $"{{\"label\":\"{new string('&', 15)}\"}}";
        expandingPayload.Length.Should().BeLessThanOrEqualTo(50);
        BrandingJsonSanitizer
            .ValidateAndSanitizeObjectJson(expandingPayload, "DraftBrandingJson", 50)
            .IsValid.Should()
            .BeFalse();

        // #4907313986: UpdateCurrentAdminSettings rejects payload that expands past 10000 after JsonSerializer escaping
        var adminId = Guid.NewGuid();
        var adminCaller = FakeCurrentUser.Authenticated().WithId(adminId);
        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(
                new Admin
                {
                    Id = adminId,
                    Username = "a",
                    Email = "a@t.co",
                    PasswordHash = "H",
                    IsActive = true,
                }
            );
        var expandingAdminJson = $"{{\"greeting\":{{\"title\":\"{new string('&', 2000)}\"}}}}";
        expandingAdminJson.Length.Should().BeLessThanOrEqualTo(10000);
        var adminSettingsRes = await new UpdateCurrentAdminSettingsCommandHandler(
            adminRepo,
            Substitute.For<IIdentityUnitOfWork>(),
            adminCaller,
            CreateLocalizer()
        ).Handle(new UpdateCurrentAdminSettingsCommand(expandingAdminJson), CancellationToken.None);
        adminSettingsRes.IsFailure.Should().BeTrue();
        adminSettingsRes.Error.Code.Should().Be(ErrorCodes.ValidationFailed);

        // #4907314012: UpdateSystemSettings accepts JSON array LayoutCatalogJson and rejects malicious element inside array
        var sysAdmin = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithId(Guid.NewGuid())
            .WithPermissions("system_settings.update");
        var customRepo = Substitute.For<ICustomizationRepository>();
        var sysSettings = new SystemSettings();
        customRepo.GetSystemSettingsAsync(Arg.Any<CancellationToken>()).Returns(sysSettings);
        var sysHandler = new UpdateSystemSettingsCommandHandler(
            customRepo,
            Substitute.For<IIdentityUnitOfWork>(),
            sysAdmin
        );

        var okCatalog = await sysHandler.Handle(
            new UpdateSystemSettingsCommand(
                LayoutCatalogJson: """[{"key":"split","name":"Split View"}]"""
            ),
            CancellationToken.None
        );
        okCatalog.IsSuccess.Should().BeTrue();
        sysSettings.LayoutCatalogJson.Should().Contain("Split View");

        var badCatalog = await sysHandler.Handle(
            new UpdateSystemSettingsCommand(
                LayoutCatalogJson: """[{"key":"<script>alert(1)</script>"}]"""
            ),
            CancellationToken.None
        );
        badCatalog.IsFailure.Should().BeTrue();

        // #4907314023 + #4907314030: ApplyTheme strips legacy customCss:"" and rejects empty theme before incrementing usage count
        var tenantId = Guid.NewGuid();
        var tenantCaller = FakeCurrentUser
            .Authenticated()
            .WithId(Guid.NewGuid())
            .ForTenant(tenantId)
            .WithPermissions("branding.manage");
        var tenantRepo = Substitute.For<ITenantRepository>();
        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "T",
            Code = "T",
            Settings = new TenantSettings { TenantId = tenantId },
        };
        tenantRepo.GetByIdAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);
        var themeRepo = Substitute.For<ILoginThemeRepository>();
        var fc = Substitute.For<IFeatureChecker>();
        fc.GetTenantTierLevelAsync(tenantId, Arg.Any<CancellationToken>()).Returns(10);
        themeRepo.GetPurchasedThemeIdsAsync(tenantId, Arg.Any<CancellationToken>()).Returns([]);

        var uowMock = Substitute.For<IIdentityUnitOfWork>();
        var nullTheme = new LoginTheme
        {
            Id = Guid.NewGuid(),
            Name = "Null",
            Slug = "null-theme",
            IsActive = true,
            IsFree = true,
            ThemeDataJson = null,
        };
        var emptyCssOnlyTheme = new LoginTheme
        {
            Id = Guid.NewGuid(),
            Name = "Empty",
            Slug = "empty-theme",
            IsActive = true,
            IsFree = true,
            ThemeDataJson = """{"customCss":""}""",
        };
        themeRepo.GetBySlugAsync("null-theme", Arg.Any<CancellationToken>()).Returns(nullTheme);
        themeRepo
            .GetBySlugAsync("empty-theme", Arg.Any<CancellationToken>())
            .Returns(emptyCssOnlyTheme);
        var applyHandler = new ApplyThemeCommandHandler(
            themeRepo,
            tenantRepo,
            tenantCaller,
            uowMock,
            fc
        );
        var nullRes = await applyHandler.Handle(
            new ApplyThemeCommand("null-theme"),
            CancellationToken.None
        );
        nullRes.IsFailure.Should().BeTrue();
        nullTheme.UsageCount.Should().Be(0);
        var emptyRes = await applyHandler.Handle(
            new ApplyThemeCommand("empty-theme"),
            CancellationToken.None
        );
        emptyRes.IsFailure.Should().BeTrue();
        emptyCssOnlyTheme.UsageCount.Should().Be(0);
        await uowMock.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);

        var legacyTheme = new LoginTheme
        {
            Id = Guid.NewGuid(),
            Name = "Default",
            Slug = "scripe-default",
            IsActive = true,
            IsFree = true,
            ThemeDataJson = """{"tokens":{"primary":"#2563EB"},"customCss":""}""",
        };
        themeRepo
            .GetBySlugAsync("scripe-default", Arg.Any<CancellationToken>())
            .Returns(legacyTheme);
        var okApply = await applyHandler.Handle(
            new ApplyThemeCommand("scripe-default"),
            CancellationToken.None
        );
        okApply.IsSuccess.Should().BeTrue();
        tenant.Settings.DraftBrandingJson.Should().NotContain("customCss");
    }

    // ── Rollout Pool Parity (#4907314049) & Authoritative Role Target (Arch #1) ──

    [Fact]
    public async Task RoleAndAdminSeeder_RolloutGrantsSecurityPolicyOnlyToQualifiedPools_AndNeverBindsByNameOrSpoofedCustomCode()
    {
        await using var harness = await CreateHarnessAsync();
        var permSettingsUpdate = CreatePermission("tenant_settings", "update");
        var permPolicyUpdate = CreatePermission("tenant_security_policy", "update");
        var permView = CreatePermission("tenant_settings", "view");
        var allPermissions = new List<Permission>
        {
            permSettingsUpdate,
            permPolicyUpdate,
            permView,
        };
        harness.SeedContext.Permissions.AddRange(allPermissions);

        var tenantWithSettingsId = Guid.NewGuid();
        var tenantWithoutSettingsId = Guid.NewGuid();
        var seedRoleId = Guid.NewGuid();

        harness.SeedContext.Tenants.AddRange(
            new Tenant
            {
                Id = tenantWithSettingsId,
                Name = "Commercial A",
                Code = "COMA",
                IsActive = true,
            },
            new Tenant
            {
                Id = tenantWithoutSettingsId,
                Name = "Commercial B",
                Code = "COMB",
                IsActive = true,
            }
        );

        var superRoleA = new Role
        {
            Id = seedRoleId,
            TenantId = tenantWithSettingsId,
            Code = $"TENANT_{tenantWithSettingsId:N}_SUPER_ADMIN",
            NameEn = "Tenant Super Admin",
            NameAr = "مدير المؤسسة",
            IsTenantSuperAdmin = true,
            IsSystem = false,
            IsActive = true,
        };
        var spoofedNameRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantWithSettingsId,
            Code = "CUSTOM_ANALYST",
            NameEn = "System Super Admin",
            NameAr = "محلل",
            IsTenantSuperAdmin = false,
            IsSystem = false,
            IsActive = true,
        };
        var spoofedCodeCustomRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantWithSettingsId,
            Code = "SYSTEM_SUPER_ADMIN",
            NameEn = "Fake Builtin",
            NameAr = "وهمي",
            IsTenantSuperAdmin = false,
            IsSystem = false,
            IsActive = true,
        };
        var superRoleB = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantWithoutSettingsId,
            Code = $"TENANT_{tenantWithoutSettingsId:N}_SUPER_ADMIN",
            NameEn = "Tenant B Super Admin",
            NameAr = "مدير ب",
            IsTenantSuperAdmin = true,
            IsSystem = false,
            IsActive = true,
        };
        harness.SeedContext.Roles.AddRange(
            superRoleA,
            superRoleB,
            spoofedNameRole,
            spoofedCodeCustomRole
        );

        // Tenant A starts with tenant_settings.update + tenant_settings.view, without tenant_security_policy.update
        harness
            .SeedContext.Set<TenantPermission>()
            .AddRange(
                new TenantPermission
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantWithSettingsId,
                    PermissionId = permSettingsUpdate.Id,
                    AssignedBy = seedRoleId,
                    AssignedAt = DateTime.UtcNow,
                },
                new TenantPermission
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantWithSettingsId,
                    PermissionId = permView.Id,
                    AssignedBy = seedRoleId,
                    AssignedAt = DateTime.UtcNow,
                },
                // Tenant B has ONLY tenant_settings.view
                new TenantPermission
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantWithoutSettingsId,
                    PermissionId = permView.Id,
                    AssignedBy = superRoleB.Id,
                    AssignedAt = DateTime.UtcNow,
                }
            );
        await harness.SeedContext.SaveChangesAsync();
        harness.SeedContext.ChangeTracker.Clear();

        var seedConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["SeedDatabase:SuperAdminInitialPassword"] = "TestBootstrap!2026",
                }
            )
            .Build();
        var hostEnv = Substitute.For<IHostEnvironment>();
        hostEnv.EnvironmentName.Returns(Environments.Development);

        using (SeedingScope.Begin())
        {
            await RoleAndAdminSeeder.SyncAsync(
                harness.SeedContext,
                Substitute.For<IPasswordHasher>(),
                allPermissions,
                NullLogger.Instance,
                CancellationToken.None,
                configuration: seedConfig,
                hostEnvironment: hostEnv
            );
        }

        // #4907314049: Tenant A receives tenant_security_policy.update in TenantPermission pool; Tenant B does NOT
        var tenantAPool = await harness
            .SeedContext.Set<TenantPermission>()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(tp => tp.TenantId == tenantWithSettingsId && !tp.IsDeleted)
            .Select(tp => tp.PermissionId)
            .ToListAsync();
        tenantAPool.Should().Contain(permPolicyUpdate.Id);

        var tenantBPool = await harness
            .SeedContext.Set<TenantPermission>()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(tp => tp.TenantId == tenantWithoutSettingsId && !tp.IsDeleted)
            .Select(tp => tp.PermissionId)
            .ToListAsync();
        tenantBPool.Should().NotContain(permPolicyUpdate.Id);

        // Arch #1: Authoritative TenantSuperAdmin receives tenant_security_policy.update,
        // while spoofed NameEn or custom non-system Code=SYSTEM_SUPER_ADMIN receives NOTHING
        var rolePerms = await harness
            .SeedContext.RolePermissions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(rp => !rp.IsDeleted)
            .ToListAsync();
        rolePerms
            .Where(rp => rp.RoleId == superRoleA.Id)
            .Select(rp => rp.PermissionId)
            .Should()
            .Contain(permPolicyUpdate.Id);
        rolePerms.Where(rp => rp.RoleId == spoofedNameRole.Id).Should().BeEmpty();
        rolePerms.Where(rp => rp.RoleId == spoofedCodeCustomRole.Id).Should().BeEmpty();
    }
}
