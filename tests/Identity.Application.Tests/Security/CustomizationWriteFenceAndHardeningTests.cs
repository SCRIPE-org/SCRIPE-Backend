using System.Collections.Concurrent;
using System.Data.Common;
using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Application.Settings;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Domain.Events;
using Core.Domain.ReferenceData;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Core.Infrastructure.Locking;
using Core.Infrastructure.Outbox;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.Persistence.Repositories;
using Core.Infrastructure.RowLevelSecurity;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.CustomerAccount;
using Identity.Application.Commands.DashboardPreset;
using Identity.Application.Commands.IdentityProvider;
using Identity.Application.Commands.Menu;
using Identity.Application.Commands.OAuthApplication;
using Identity.Application.Commands.Role;
using Identity.Application.Commands.Tenant;
using Identity.Application.Commands.Theme;
using Identity.Application.DTOs.Auth;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Queries.Menu;
using Identity.Application.Queries.Tenant;
using Identity.Application.Services;
using Identity.Application.Validation;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.BackgroundJobs;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using OpenIddict.Abstractions;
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
            .OrderBy(o => o.OccurredOn)
            .ToListAsync();
        outboxEvents.Should().HaveCount(2);
        var auditJsonOpts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var deserializedAudits = outboxEvents
            .Select(o =>
                JsonSerializer.Deserialize<EntityChangeAuditCommittedEvent>(
                    o.Content,
                    auditJsonOpts
                )!
            )
            .ToList();
        deserializedAudits.Should().OnlyContain(e => e.AuditLog.TenantId == tenantId);
        deserializedAudits.Should().OnlyContain(e => e.AuditLog.EntityType == "TenantSettings");
        deserializedAudits.Select(e => e.AuditLog.UserId).Should().Contain(tenantAdminId);
        deserializedAudits.Select(e => e.AuditLog.UserId).Should().Contain(delegatedAdminId);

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

        // #4921703532: Reload persisted TenantSettings directly from database after preset apply
        var afterPresetSettings = await harness
            .SeedContext.TenantSettings.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(s => s.TenantId == tenantId);
        afterPresetSettings.DashboardThemeJson.Should().Contain("\"colorTheme\":\"blue\"");
        afterPresetSettings.CompanyName.Should().Be("Zamalek Club");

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
        finalSettings.CompanyName.Should().Be("Zamalek Club");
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

        var stagedPresets = new ConcurrentBag<DashboardPreset>();
        var committedPresets = new ConcurrentBag<DashboardPreset>();
        var customRepo = Substitute.For<ICustomizationRepository>();
        var tenantRepo = Substitute.For<ITenantRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var featureChecker = Substitute.For<IFeatureChecker>();
        var distLock = Substitute.For<IDistributedLock>();
        var lockLease = Substitute.For<IAsyncDisposable>();
        var commitEntered = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var allowFirstCommit = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var saveAttempt = 0;
        var countChecks = 0;

        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result>>>()(ci.Arg<CancellationToken>())
            );
        uow.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                if (Interlocked.Increment(ref saveAttempt) == 1)
                {
                    commitEntered.TrySetResult();
                    await allowFirstCommit.Task;
                }

                while (stagedPresets.TryTake(out var staged))
                {
                    committedPresets.Add(staged);
                }

                return 1;
            });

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
            .Returns(_ =>
            {
                Interlocked.Increment(ref countChecks);
                return Task.FromResult(committedPresets.Count);
            });
        customRepo
            .AddDashboardPresetAsync(Arg.Any<DashboardPreset>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                stagedPresets.Add(ci.Arg<DashboardPreset>());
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
        using var testCts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        Task<Result<string>> firstTask = Task.FromResult(
            Result.Failure<string>(Error.Problem("UNSET", "Unset"))
        );
        Task<Result<string>> secondTask = Task.FromResult(
            Result.Failure<string>(Error.Problem("UNSET", "Unset"))
        );
        try
        {
            firstTask = handler.Handle(new SaveDashboardPresetCommand(longName), testCts.Token);
            var reachedPause = await Task.WhenAny(commitEntered.Task, firstTask)
                .WaitAsync(testCts.Token);
            if (reachedPause == firstTask)
            {
                var early = await firstTask;
                throw new InvalidOperationException(
                    $"Expected first request to pause inside SaveChangesAsync before completing (IsSuccess={early.IsSuccess}, Error={early.Error?.Code}:{early.Error?.Message})."
                );
            }

            committedPresets.Should().BeEmpty();

            secondTask = handler.Handle(new SaveDashboardPresetCommand(longName), testCts.Token);
            await Task.Delay(35, testCts.Token);
            Volatile.Read(ref countChecks).Should().Be(1);
            secondTask.IsCompleted.Should().BeFalse();

            allowFirstCommit.TrySetResult();
            var results = await Task.WhenAll(firstTask, secondTask).WaitAsync(testCts.Token);

            results.Count(r => r.IsSuccess).Should().Be(1);
            results
                .Count(r => r.IsFailure && r.Error.Code == ErrorCodes.QuotaExceeded)
                .Should()
                .Be(1);
            committedPresets.Should().HaveCount(1);
            committedPresets.Single().Slug.Length.Should().BeLessThanOrEqualTo(100);
            await distLock
                .Received(2)
                .AcquireAsync(
                    $"dashboard-preset:quota-lock:{tenantId:N}",
                    Arg.Any<TimeSpan>(),
                    Arg.Any<TimeSpan>(),
                    Arg.Any<CancellationToken>()
                );
        }
        finally
        {
            allowFirstCommit.TrySetResult();
            if (!firstTask.IsCompleted || !secondTask.IsCompleted)
            {
                try
                {
                    await Task.WhenAll(firstTask, secondTask).WaitAsync(TimeSpan.FromSeconds(2));
                }
                catch
                {
                    // Bounded cleanup drain before test exits.
                }
            }
        }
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

        var menuUow = Substitute.For<IIdentityUnitOfWork>();
        menuUow
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<Guid>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<Guid>>>>()(ci.Arg<CancellationToken>())
            );

        var handler = new SaveMenuOverrideCommandHandler(
            overrideRepo,
            menuRepo,
            caller,
            menuUow,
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
            .GetEnabledForCustomerAccountsAsync(
                tenantId,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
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
        tenantRepo
            .GetByIdAsync(tenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(tenant);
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
        rbRes.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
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

    // ── R2 Hardening: Audit Truncation, Real DataScopeService all_tenants Grant, 403-before-409 Ordering ──

    [Fact]
    public async Task R2_SecurityPolicyAuditTruncatesOversizedHeaders_RealAllTenantsScopeGrantWorks_AndSettingsPolicyReturns403Before409()
    {
        await using var harness = await CreateHarnessAsync();
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var delegatedAdminId = Guid.NewGuid();
        var idEnc = CreatePassthroughEncryption();

        harness.SeedContext.Tenants.Add(
            new Tenant
            {
                Id = tenantId,
                Name = "R2 Org",
                Code = "R2ORG",
                IsActive = true,
                Settings = new TenantSettings { TenantId = tenantId, PasswordMinLength = 8 },
            }
        );
        await harness.SeedContext.SaveChangesAsync();
        harness.SeedContext.ChangeTracker.Clear();

        var callerWithGrant = FakeCurrentUser
            .Authenticated()
            .WithId(delegatedAdminId)
            .WithUsername(new string('u', 160))
            .WithPermissions("tenant_security_policy.update");

        var httpInfo = Substitute.For<IHttpContextInfo>();
        httpInfo.IpAddress.Returns(new string('9', 90));
        httpInfo.UserAgent.Returns(new string('a', 700));
        httpInfo.CorrelationId.Returns(new string('c', 80));

        var grantResolver = Substitute.For<IScopeGrantResolver>();
        grantResolver
            .GetActiveGrantAsync(
                delegatedAdminId,
                "tenant_security_policy.update",
                Arg.Any<CancellationToken>()
            )
            .Returns(new ActiveScopeGrant(DataScope.AllTenants, DateTime.UtcNow.AddHours(1)));
        var realAllTenantsScope = new DataScopeService(callerWithGrant, null, grantResolver);

        var ungrantedCaller = FakeCurrentUser
            .Authenticated()
            .WithId(Guid.NewGuid())
            .WithPermissions("tenant_security_policy.update");
        var realEmptyScope = new DataScopeService(ungrantedCaller);

        // Unconfigured/empty DataScopeService fails closed even with non-null target
        await using (var denyDb = harness.CreateEnforcedContext(ungrantedCaller))
        {
            var denied = await new UpdateTenantSecurityPolicyCommandHandler(
                new TenantRepository(denyDb),
                realEmptyScope,
                new IdentityUnitOfWork(denyDb),
                ungrantedCaller,
                CreateLocalizer(),
                rlsElevation: new RlsElevationScope()
            ).Handle(
                new UpdateTenantSecurityPolicyCommand(tenantId, PasswordMinLength: 10),
                CancellationToken.None
            );
            denied.IsFailure.Should().BeTrue();
            denied.Error.Code.Should().Be(ErrorCodes.NotFound);
        }

        // Real DataScopeService with active all_tenants ScopeGrant succeeds + truncates oversized audit fields (#4921715403 / #4921703445 / REV L74)
        AuditLog? capturedAudit = null;
        var auditService = Substitute.For<IAuditService>();
        auditService
            .WriteCommittedEntityChangeAsync(
                Arg.Do<AuditLog>(a => capturedAudit = a),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.CompletedTask);

        await using (var grantDb = harness.CreateEnforcedContext(callerWithGrant))
        {
            var latestRv = (
                await grantDb
                    .TenantSettings.IgnoreQueryFilters()
                    .AsNoTracking()
                    .SingleAsync(s => s.TenantId == tenantId)
            ).RowVersion;

            var ok = await new UpdateTenantSecurityPolicyCommandHandler(
                new TenantRepository(grantDb),
                realAllTenantsScope,
                new IdentityUnitOfWork(grantDb),
                callerWithGrant,
                CreateLocalizer(),
                auditService: auditService,
                httpContextInfo: httpInfo,
                customizationRepository: new CustomizationRepository(grantDb),
                rlsElevation: new RlsElevationScope()
            ).Handle(
                new UpdateTenantSecurityPolicyCommand(
                    tenantId,
                    PasswordMinLength: 14,
                    RowVersion: latestRv
                ),
                CancellationToken.None
            );
            ok.IsSuccess.Should().BeTrue();
        }

        capturedAudit.Should().NotBeNull();
        capturedAudit!.Username!.Length.Should().Be(100);
        capturedAudit.IpAddress!.Length.Should().Be(50);
        capturedAudit.UserAgent!.Length.Should().Be(500);
        capturedAudit.CorrelationId!.Length.Should().Be(50);

        // #4921703458 & #4921703471: UpdateTenantSettings checks authorization BEFORE policy check BEFORE RowVersion 409
        var staleRv = Guid.NewGuid().ToByteArray();
        var unauthorizedAdmin = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithId(Guid.NewGuid())
            .WithPermissions("tenants.update");
        var wrongScope = Substitute.For<IDataScopeService>();
        wrongScope
            .GetAccessibleTenantIdsAsync("tenants.update", Arg.Any<CancellationToken>())
            .Returns([otherTenantId]);

        await using (var unauthDb = harness.CreateEnforcedContext(unauthorizedAdmin))
        {
            var authFirst = await new UpdateTenantSettingsCommandHandler(
                new TenantRepository(unauthDb),
                idEnc,
                wrongScope,
                new IdentityUnitOfWork(unauthDb),
                Substitute.For<AstraFlow.Mediator.IPublisher>(),
                unauthorizedAdmin,
                CreateLocalizer(),
                rlsElevation: new RlsElevationScope()
            ).Handle(
                new UpdateTenantSettingsCommand(idEnc.Encrypt(tenantId), Require2FA: true)
                {
                    RowVersion = staleRv,
                },
                CancellationToken.None
            );
            authFirst.IsFailure.Should().BeTrue();
            authFirst.Error.Code.Should().Be(ErrorCodes.NotFound);
        }

        var fullScope = Substitute.For<IDataScopeService>();
        fullScope
            .GetAccessibleTenantIdsAsync("tenants.update", Arg.Any<CancellationToken>())
            .Returns([tenantId]);
        await using (var settingsDb = harness.CreateEnforcedContext(unauthorizedAdmin))
        {
            var policyBeforeConcurrency = await new UpdateTenantSettingsCommandHandler(
                new TenantRepository(settingsDb),
                idEnc,
                fullScope,
                new IdentityUnitOfWork(settingsDb),
                Substitute.For<AstraFlow.Mediator.IPublisher>(),
                unauthorizedAdmin,
                CreateLocalizer(),
                rlsElevation: new RlsElevationScope()
            ).Handle(
                new UpdateTenantSettingsCommand(idEnc.Encrypt(tenantId), Require2FA: true)
                {
                    RowVersion = staleRv,
                },
                CancellationToken.None
            );
            policyBeforeConcurrency.IsFailure.Should().BeTrue();
            policyBeforeConcurrency
                .Error.Code.Should()
                .Be("Identity.SecurityPolicyMutationForbidden");

            var validUpdate = await new UpdateTenantSettingsCommandHandler(
                new TenantRepository(settingsDb),
                idEnc,
                fullScope,
                new IdentityUnitOfWork(settingsDb),
                Substitute.For<AstraFlow.Mediator.IPublisher>(),
                unauthorizedAdmin,
                CreateLocalizer(),
                rlsElevation: new RlsElevationScope()
            ).Handle(
                new UpdateTenantSettingsCommand(
                    idEnc.Encrypt(tenantId),
                    CompanyName: "Updated Cross Tenant"
                ),
                CancellationToken.None
            );
            validUpdate.IsSuccess.Should().BeTrue();
        }

        var reloaded = await harness
            .SeedContext.TenantSettings.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(s => s.TenantId == tenantId);
        reloaded.PasswordMinLength.Should().Be(14);
        reloaded.CompanyName.Should().Be("Updated Cross Tenant");
    }

    // ── R2 Hardening: Duplicate-Key Legacy JSON (#4921703495) & Same-Second Preset Slugs (#4921703408) ──

    [Fact]
    public async Task R2_DuplicateJsonKeysNormalizeSafely_AndSameSecondLongPresetsGenerateUniqueBoundedSlugs()
    {
        await using var harness = await CreateHarnessAsync();
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        const string dupJson =
            """{"primary":"#112233","headline":"Old","headline":"New","customCss":""}""";

        // Unit check on BrandingJsonSanitizer deduplication (last-wins, customCss stripped)
        var normalized = BrandingJsonSanitizer.StripEmptyLegacyCustomCss(dupJson);
        normalized.Should().NotBeNull();
        normalized.Should().Contain("\"headline\":\"New\"");
        normalized.Should().NotContain("\"headline\":\"Old\"");
        normalized.Should().NotContain("customCss");
        var sanitized = BrandingJsonSanitizer.ValidateAndSanitizeObjectJson(
            normalized!,
            "DraftBrandingJson",
            5000
        );
        sanitized.IsValid.Should().BeTrue();
        sanitized.SanitizedJson.Should().Contain("\"headline\":\"New\"");

        var applyThemeId = Guid.NewGuid();
        var untouchedBackfillThemeId = Guid.NewGuid();
        harness.SeedContext.Tenants.Add(
            new Tenant
            {
                Id = tenantId,
                Name = "Dup Json Club",
                Code = "DJC",
                IsActive = true,
                Settings = new TenantSettings
                {
                    TenantId = tenantId,
                    DashboardThemeJson = """{"colorTheme":"blue"}""",
                    DraftBrandingJson = dupJson,
                    LoginBrandingJson = dupJson,
                },
            }
        );
        harness.SeedContext.Admins.Add(
            new Admin
            {
                Id = adminId,
                TenantId = tenantId,
                Username = "djc_admin",
                Email = "djc@test.local",
                PasswordHash = "H",
                IsActive = true,
            }
        );
        harness.SeedContext.LoginThemes.AddRange(
            new LoginTheme
            {
                Id = applyThemeId,
                Name = "Dup Theme",
                Slug = "dup-theme",
                IsFree = true,
                IsActive = true,
                IsSystem = false,
                ThemeDataJson = dupJson,
            },
            new LoginTheme
            {
                Id = untouchedBackfillThemeId,
                Name = "Backfill Legacy BuiltIn",
                Slug = "backfill-legacy-builtin",
                IsFree = true,
                IsActive = true,
                IsSystem = true,
                ThemeDataJson = dupJson,
            }
        );
        await harness.SeedContext.SaveChangesAsync();
        harness.SeedContext.ChangeTracker.Clear();

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(adminId)
            .ForTenant(tenantId)
            .WithPermissions("branding.manage", "tenant_settings.update");

        // PublishTenantBranding + ApplyTheme + BackfillSeeder all persist last-wins headline without customCss
        await using (var db = harness.CreateEnforcedContext(caller))
        {
            var version = (
                await db.TenantSettings.AsNoTracking().SingleAsync(s => s.TenantId == tenantId)
            ).SettingsVersion;
            var pubRes = await new PublishTenantBrandingCommandHandler(
                new TenantRepository(db),
                new CustomizationRepository(db),
                new IdentityUnitOfWork(db),
                caller,
                CreateLocalizer()
            ).Handle(new PublishTenantBrandingCommand(version), CancellationToken.None);
            pubRes.IsSuccess.Should().BeTrue();

            var publishedRow = await db
                .TenantSettings.AsNoTracking()
                .SingleAsync(s => s.TenantId == tenantId);
            publishedRow.LoginBrandingJson.Should().Contain("\"headline\":\"New\"");
            publishedRow.LoginBrandingJson.Should().NotContain("\"headline\":\"Old\"");
            publishedRow.LoginBrandingJson.Should().NotContain("customCss");

            var themeFc = Substitute.For<IFeatureChecker>();
            themeFc.GetTenantTierLevelAsync(tenantId, Arg.Any<CancellationToken>()).Returns(10);
            var applyRes = await new ApplyThemeCommandHandler(
                new LoginThemeRepository(db),
                new TenantRepository(db),
                caller,
                new IdentityUnitOfWork(db),
                themeFc,
                new RlsElevationScope()
            ).Handle(new ApplyThemeCommand("dup-theme"), CancellationToken.None);
            applyRes.IsSuccess.Should().BeTrue();

            var appliedRow = await db
                .TenantSettings.AsNoTracking()
                .SingleAsync(s => s.TenantId == tenantId);
            appliedRow.DraftBrandingJson.Should().Contain("\"headline\":\"New\"");
            appliedRow.DraftBrandingJson.Should().NotContain("\"headline\":\"Old\"");
            appliedRow.DraftBrandingJson.Should().NotContain("customCss");
        }

        using (SeedingScope.Begin())
        {
            await IdentityTenantBackfillSeeder.EnsureAsync(
                harness.SeedContext,
                NullLogger.Instance,
                CancellationToken.None
            );
        }

        var backfilledTheme = await harness
            .SeedContext.LoginThemes.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(t => t.Id == untouchedBackfillThemeId);
        backfilledTheme.ThemeDataJson.Should().Contain("\"headline\":\"New\"");
        backfilledTheme.ThemeDataJson.Should().NotContain("\"headline\":\"Old\"");
        backfilledTheme.ThemeDataJson.Should().NotContain("customCss");

        // #4921703408 & #4933207502 & REV L79: Fixed-clock same-second 80-char preset names prove unique suffix distinguishes slugs
        DashboardPresetQuotaLockHelper
            .LeaseExpiry.Should()
            .BeGreaterThan(DashboardPresetQuotaLockHelper.CriticalSectionTimeout);
        var fixedClock = new FixedTimeProvider(
            new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero)
        );
        await using (var presetDb = harness.CreateEnforcedContext(caller))
        {
            var fc = Substitute.For<IFeatureChecker>();
            fc.IsEnabledAsync(
                    tenantId,
                    "Identity.DashboardBuilder.Presets.Enabled",
                    Arg.Any<CancellationToken>()
                )
                .Returns(true);
            fc.GetLimitAsync(
                    tenantId,
                    "Identity.DashboardBuilder.Presets.MaxSaved",
                    Arg.Any<CancellationToken>()
                )
                .Returns(10);

            var presetHandler = new SaveDashboardPresetCommandHandler(
                new CustomizationRepository(presetDb),
                new TenantRepository(presetDb),
                CreatePassthroughEncryption(),
                new IdentityUnitOfWork(presetDb),
                caller,
                CreateLocalizer(),
                fc,
                timeProvider: fixedClock
            );

            var baseName = new string('p', 79);
            var p1 = await presetHandler.Handle(
                new SaveDashboardPresetCommand(baseName + "a"),
                CancellationToken.None
            );
            var p2 = await presetHandler.Handle(
                new SaveDashboardPresetCommand(baseName + "b"),
                CancellationToken.None
            );
            p1.IsSuccess.Should().BeTrue();
            p2.IsSuccess.Should().BeTrue();
            p1.Value.Should().NotBe(p2.Value);
        }

        var slugs = await harness
            .SeedContext.DashboardPresets.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(p => p.TenantId == tenantId)
            .Select(p => p.Slug)
            .ToListAsync();
        slugs.Should().HaveCount(2);
        slugs.Distinct(StringComparer.Ordinal).Should().HaveCount(2);
        slugs.Should().OnlyContain(s => s.Length <= 100);
        slugs.Should().OnlyContain(s => s.Contains("-20261215120000-", StringComparison.Ordinal));
    }

    // ── R2 Hardening: Menu Override 34-Level Hierarchy (#4921703485), Delete-Exposed & Tenant->User Cycles (#4921703427/#4921703436) ──

    [Fact]
    public async Task R2_MenuOverrides_AllowDeepAcyclicHierarchies_AndBlockDeleteExposedOrTenantAffectedUserCycles()
    {
        await using var harness = await CreateHarnessAsync();
        var tenantId = Guid.NewGuid();
        var workspaceId = Guid.NewGuid();
        var userA = Guid.NewGuid();
        var tenantAdminId = Guid.NewGuid();

        harness.SeedContext.Tenants.Add(
            new Tenant
            {
                Id = tenantId,
                Name = "Menu Club",
                Code = "MENU",
                IsActive = true,
            }
        );
        harness.SeedContext.Workspaces.Add(
            new Workspace
            {
                Id = workspaceId,
                Key = "admin",
                NameEn = "Admin",
                NameAr = "إدارة",
                IsActive = true,
            }
        );

        // 34-level base acyclic chain: level[0] (root) <- level[1] <- ... <- level[33]
        var chain = new List<MenuItem>();
        for (var i = 0; i < 34; i++)
        {
            var item = new MenuItem
            {
                Id = Guid.NewGuid(),
                WorkspaceId = workspaceId,
                Slug = $"lvl-{i}",
                NameEn = $"Lvl {i}",
                NameAr = $"م {i}",
                ParentMenuItemId = i == 0 ? null : chain[i - 1].Id,
                IsActive = true,
            };
            chain.Add(item);
        }
        var extraItem = new MenuItem
        {
            Id = Guid.NewGuid(),
            WorkspaceId = workspaceId,
            Slug = "lvl-extra",
            NameEn = "Extra",
            NameAr = "إضافي",
            IsActive = true,
        };
        harness.SeedContext.MenuItems.AddRange(chain);
        harness.SeedContext.MenuItems.Add(extraItem);
        await harness.SeedContext.SaveChangesAsync();
        harness.SeedContext.ChangeTracker.Clear();

        var tenantCaller = FakeCurrentUser
            .Authenticated()
            .WithId(tenantAdminId)
            .ForTenant(tenantId)
            .WithPermissions("menus.customize_tenant", "menus.customize");
        var userCaller = FakeCurrentUser
            .Authenticated()
            .WithId(userA)
            .ForTenant(tenantId)
            .WithPermissions("menus.customize");

        // #4921703485: Reparenting extraItem under level 33 (35-deep acyclic chain) must succeed (no >32 depth cutoff)
        await using (var deepDb = harness.CreateEnforcedContext(userCaller))
        {
            var deepRes = await new SaveMenuOverrideCommandHandler(
                new TenantMenuOverrideRepository(deepDb),
                new MenuItemRepository(deepDb),
                userCaller,
                new IdentityUnitOfWork(deepDb),
                CreateLocalizer(),
                rlsElevation: new RlsElevationScope()
            ).Handle(
                new SaveMenuOverrideCommand(
                    extraItem.Id,
                    MenuOverrideScope.User,
                    null,
                    null,
                    null,
                    ParentMenuItemIdOverride: chain[^1].Id,
                    false
                ),
                CancellationToken.None
            );
            deepRes.IsSuccess.Should().BeTrue();
        }

        // #4921703436: UserA sets chain[0].Parent = chain[1]? No, base has chain[1] -> chain[0].
        // Set UserA: extraItem.Parent = chain[0] (now extraItem -> chain[0]). Next, Tenant sets chain[0].Parent = extraItem -> CYCLE for UserA!
        await using (var tenantDb = harness.CreateEnforcedContext(tenantCaller))
        {
            var tenantCycle = await new SaveMenuOverrideCommandHandler(
                new TenantMenuOverrideRepository(tenantDb),
                new MenuItemRepository(tenantDb),
                tenantCaller,
                new IdentityUnitOfWork(tenantDb),
                CreateLocalizer(),
                rlsElevation: new RlsElevationScope()
            ).Handle(
                new SaveMenuOverrideCommand(
                    chain[0].Id,
                    MenuOverrideScope.Tenant,
                    null,
                    null,
                    null,
                    ParentMenuItemIdOverride: extraItem.Id,
                    false
                ),
                CancellationToken.None
            );
            tenantCycle.IsFailure.Should().BeTrue();
            tenantCycle.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        }

        // #4921703427: User override breaking a tenant-level parent cycle cannot be deleted to expose the cycle.
        // Setup: Tenant sets chain[0].Parent = chain[2]. UserA has chain[0].Parent = Guid.Empty (breaks cycle) + chain[2].Parent = chain[0] (valid).
        // Deleting UserA's chain[0] override would re-expose Tenant(chain[0] -> chain[2]) + User(chain[2] -> chain[0]).
        var itemP = new MenuItem
        {
            Id = Guid.NewGuid(),
            WorkspaceId = workspaceId,
            Slug = "cyc-p",
            NameEn = "P",
            NameAr = "ب",
            IsActive = true,
        };
        var itemQ = new MenuItem
        {
            Id = Guid.NewGuid(),
            WorkspaceId = workspaceId,
            Slug = "cyc-q",
            NameEn = "Q",
            NameAr = "ك",
            IsActive = true,
        };
        var tenantPOv = new TenantMenuOverride
        {
            Id = Guid.NewGuid(),
            MenuItemId = itemP.Id,
            TenantId = tenantId,
            Scope = MenuOverrideScope.Tenant,
            ParentMenuItemIdOverride = itemQ.Id,
        };
        var userPBreakOv = new TenantMenuOverride
        {
            Id = Guid.NewGuid(),
            MenuItemId = itemP.Id,
            TenantId = tenantId,
            AdminId = userA,
            Scope = MenuOverrideScope.User,
            ParentMenuItemIdOverride = Guid.Empty,
        };
        var userQOv = new TenantMenuOverride
        {
            Id = Guid.NewGuid(),
            MenuItemId = itemQ.Id,
            TenantId = tenantId,
            AdminId = userA,
            Scope = MenuOverrideScope.User,
            ParentMenuItemIdOverride = itemP.Id,
        };
        harness.SeedContext.MenuItems.AddRange(itemP, itemQ);
        harness.SeedContext.TenantMenuOverrides.AddRange(tenantPOv, userPBreakOv, userQOv);
        await harness.SeedContext.SaveChangesAsync();
        harness.SeedContext.ChangeTracker.Clear();

        await using (var delDb = harness.CreateEnforcedContext(userCaller))
        {
            var deleteCycleRes = await new DeleteMenuOverrideCommandHandler(
                new TenantMenuOverrideRepository(delDb),
                userCaller,
                new IdentityUnitOfWork(delDb),
                CreateLocalizer(),
                rlsElevation: new RlsElevationScope(),
                menuItemRepository: new MenuItemRepository(delDb)
            ).Handle(new DeleteMenuOverrideCommand(userPBreakOv.Id), CancellationToken.None);
            deleteCycleRes.IsFailure.Should().BeTrue();
            deleteCycleRes.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        }

        // Tenant-scope delete exposing User cycle via fallback to Base:
        // Base: itemX.Parent = itemY; Tenant: itemX.Parent = Guid.Empty (root); User: itemY.Parent = itemX.
        // Deleting Tenant(itemX -> root) drops itemX back to Base(itemX -> itemY), cycling with User(itemY -> itemX).
        var itemX = new MenuItem
        {
            Id = Guid.NewGuid(),
            WorkspaceId = workspaceId,
            Slug = "tx",
            NameEn = "TX",
            NameAr = "س",
            IsActive = true,
        };
        var itemY = new MenuItem
        {
            Id = Guid.NewGuid(),
            WorkspaceId = workspaceId,
            Slug = "ty",
            NameEn = "TY",
            NameAr = "ص",
            IsActive = true,
        };
        itemX.ParentMenuItemId = itemY.Id;
        var tenantXOv = new TenantMenuOverride
        {
            Id = Guid.NewGuid(),
            MenuItemId = itemX.Id,
            TenantId = tenantId,
            Scope = MenuOverrideScope.Tenant,
            ParentMenuItemIdOverride = Guid.Empty,
        };
        var userYOv = new TenantMenuOverride
        {
            Id = Guid.NewGuid(),
            MenuItemId = itemY.Id,
            TenantId = tenantId,
            AdminId = userA,
            Scope = MenuOverrideScope.User,
            ParentMenuItemIdOverride = itemX.Id,
        };
        harness.SeedContext.MenuItems.AddRange(itemX, itemY);
        harness.SeedContext.TenantMenuOverrides.AddRange(tenantXOv, userYOv);
        await harness.SeedContext.SaveChangesAsync();
        harness.SeedContext.ChangeTracker.Clear();

        await using (var tenantDelDb = harness.CreateEnforcedContext(tenantCaller))
        {
            var tenantDelRes = await new DeleteMenuOverrideCommandHandler(
                new TenantMenuOverrideRepository(tenantDelDb),
                tenantCaller,
                new IdentityUnitOfWork(tenantDelDb),
                CreateLocalizer(),
                rlsElevation: new RlsElevationScope(),
                menuItemRepository: new MenuItemRepository(tenantDelDb)
            ).Handle(new DeleteMenuOverrideCommand(tenantXOv.Id), CancellationToken.None);
            tenantDelRes.IsFailure.Should().BeTrue();
            tenantDelRes.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        }
    }

    // ── R2 Hardening: Rollout Revocation Persistence (#4921703501) & Custom T_SCRIPE_ Guard (REV L76) ──

    [Fact]
    public async Task R2_ExplicitSecurityPolicyRevocationPersistsAcrossRestartSeeding_AndReservedTScripeRoleCreationOrSpoofedSeedingIsBlocked()
    {
        await using var harness = await CreateHarnessAsync();
        var parentTenantId = Guid.NewGuid();
        var childTenantId = Guid.NewGuid();
        var internalTenantId = Guid.NewGuid();
        var idEnc = CreatePassthroughEncryption();

        var permView = CreatePermission("tenant_settings", "view");
        var permSettingsUpdate = CreatePermission("tenant_settings", "update");
        var permPolicyUpdate = CreatePermission("tenant_security_policy", "update");
        List<Permission> allPermissions = [permView, permSettingsUpdate, permPolicyUpdate];

        harness.SeedContext.Permissions.AddRange(allPermissions);
        harness.SeedContext.Tenants.AddRange(
            new Tenant
            {
                Id = parentTenantId,
                Name = "Parent Club",
                Code = "PRNT",
                IsActive = true,
            },
            new Tenant
            {
                Id = childTenantId,
                ParentTenantId = parentTenantId,
                Name = "Child Club",
                Code = "CHLD",
                IsActive = true,
            },
            new Tenant
            {
                Id = internalTenantId,
                Name = "SCRIPE",
                Code = InternalTenantConstants.ScripeTenantCode,
                EditionName = InternalTenantConstants.ScripeInternalEditionName,
                Kind = TenantKind.Internal,
                IsActive = true,
            }
        );

        var parentSuperRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = parentTenantId,
            Code = "PRNT_SA",
            NameEn = "Tenant Super Admin",
            NameAr = "مدير عام",
            IsTenantSuperAdmin = true,
            IsActive = true,
        };
        var childSuperRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = childTenantId,
            Code = "CHLD_SA",
            NameEn = "Tenant Super Admin",
            NameAr = "مدير عام",
            IsTenantSuperAdmin = true,
            IsActive = true,
        };
        var seededTScripeRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = internalTenantId,
            Code = "T_SCRIPE_AUDITOR",
            NameEn = "System Seeded Auditor",
            NameAr = "مدقق",
            CreatedBy = null,
            IsActive = true,
        };
        var userCreatedTScripeRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = internalTenantId,
            Code = "T_SCRIPE_IT_SEC",
            NameEn = "Custom Forged IT Sec",
            NameAr = "مخصص",
            CreatedBy = Guid.NewGuid(),
            IsActive = true,
        };
        harness.SeedContext.Roles.AddRange(
            parentSuperRole,
            childSuperRole,
            seededTScripeRole,
            userCreatedTScripeRole
        );

        harness
            .SeedContext.Set<TenantPermission>()
            .AddRange(
                new TenantPermission
                {
                    Id = Guid.NewGuid(),
                    TenantId = internalTenantId,
                    PermissionId = permView.Id,
                    AssignedBy = seededTScripeRole.Id,
                    AssignedAt = DateTime.UtcNow,
                },
                new TenantPermission
                {
                    Id = Guid.NewGuid(),
                    TenantId = parentTenantId,
                    PermissionId = permSettingsUpdate.Id,
                    AssignedBy = parentSuperRole.Id,
                    AssignedAt = DateTime.UtcNow,
                },
                new TenantPermission
                {
                    Id = Guid.NewGuid(),
                    TenantId = parentTenantId,
                    PermissionId = permPolicyUpdate.Id,
                    AssignedBy = parentSuperRole.Id,
                    AssignedAt = DateTime.UtcNow,
                },
                new TenantPermission
                {
                    Id = Guid.NewGuid(),
                    TenantId = childTenantId,
                    PermissionId = permSettingsUpdate.Id,
                    AssignedBy = childSuperRole.Id,
                    AssignedAt = DateTime.UtcNow,
                },
                new TenantPermission
                {
                    Id = Guid.NewGuid(),
                    TenantId = childTenantId,
                    PermissionId = permPolicyUpdate.Id,
                    AssignedBy = childSuperRole.Id,
                    AssignedAt = DateTime.UtcNow,
                }
            );
        await harness.SeedContext.SaveChangesAsync();
        await harness
            .SeedContext.Roles.IgnoreQueryFilters()
            .Where(r => r.Id == seededTScripeRole.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.CreatedBy, (Guid?)null));
        harness.SeedContext.ChangeTracker.Clear();

        // Explicit revocation via UpdateTenantPermissionsCommandHandler (Parent + Cascaded Child)
        var sysAdmin = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithId(Guid.NewGuid())
            .WithPermissions("tenants.update");
        var scopeAll = Substitute.For<IDataScopeService>();
        scopeAll
            .GetAccessibleTenantIdsAsync("tenants.update", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);

        await using (var updateDb = harness.CreateEnforcedContext(sysAdmin))
        {
            var revokeRes = await new UpdateTenantPermissionsCommandHandler(
                new TenantRepository(updateDb),
                new PermissionRepository(updateDb),
                new TenantPermissionRepository(updateDb),
                new RolePermissionRepository(updateDb),
                idEnc,
                new IdentityUnitOfWork(updateDb),
                scopeAll,
                sysAdmin,
                Substitute.For<IAuditService>(),
                Substitute.For<IAdminPermissionCache>(),
                Substitute.For<AstraFlow.Mediator.IPublisher>(),
                CreateLocalizer(),
                rlsElevation: new RlsElevationScope()
            ).Handle(
                new UpdateTenantPermissionsCommand(
                    idEnc.Encrypt(parentTenantId),
                    [idEnc.Encrypt(permSettingsUpdate.Id)]
                ),
                CancellationToken.None
            );
            revokeRes.IsSuccess.Should().BeTrue();
        }

        // Subsequent startup RoleAndAdminSeeder.SyncAsync must NOT re-grant tenant_security_policy.update to parent OR child,
        // and must NOT assign default permissions to a user-created T_SCRIPE_* role with non-null CreatedBy (REV L76).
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

        var auditorProvider =
            Substitute.For<Core.Application.Abstractions.Seeding.IModulePermissionProvider>();
        auditorProvider
            .GetPermissions()
            .Returns([
                new Core.Application.Abstractions.Seeding.PermissionDefinition(
                    "tenant_settings",
                    "view",
                    "View settings",
                    "عرض الإعدادات",
                    "View Settings",
                    "عرض الإعدادات",
                    DefaultRoles: ["T_SCRIPE_AUDITOR", "T_SCRIPE_IT_SEC"]
                ),
            ]);

        using (SeedingScope.Begin())
        {
            await RoleAndAdminSeeder.SyncAsync(
                harness.SeedContext,
                Substitute.For<IPasswordHasher>(),
                allPermissions,
                NullLogger.Instance,
                CancellationToken.None,
                permissionProviders: [auditorProvider],
                configuration: seedConfig,
                hostEnvironment: hostEnv
            );
        }

        var remainingPerms = await harness
            .SeedContext.Set<TenantPermission>()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(tp =>
                !tp.IsDeleted && (tp.TenantId == parentTenantId || tp.TenantId == childTenantId)
            )
            .ToListAsync();
        remainingPerms
            .Where(tp => tp.TenantId == parentTenantId)
            .Select(tp => tp.PermissionId)
            .Should()
            .Equal(permSettingsUpdate.Id);
        remainingPerms
            .Where(tp => tp.TenantId == childTenantId)
            .Select(tp => tp.PermissionId)
            .Should()
            .Equal(permSettingsUpdate.Id);

        var seededRolePerms = await harness
            .SeedContext.RolePermissions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(rp => rp.RoleId == seededTScripeRole.Id && !rp.IsDeleted)
            .Select(rp => rp.PermissionId)
            .ToListAsync();
        seededRolePerms.Should().Contain(permView.Id);

        var forgedRolePerms = await harness
            .SeedContext.RolePermissions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(rp => rp.RoleId == userCreatedTScripeRole.Id && !rp.IsDeleted)
            .ToListAsync();
        forgedRolePerms.Should().BeEmpty();

        // CreateRoleCommandHandler rejects reserved T_SCRIPE_ prefix case-insensitively on real repositories
        var internalCaller = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithId(Guid.NewGuid())
            .WithPermissions("roles.create");
        await using (var roleDb = harness.CreateEnforcedContext(internalCaller))
        {
            var createRoleRes = await new CreateRoleCommandHandler(
                new RoleRepository(roleDb),
                new AdminRepository(roleDb, internalCaller),
                new TenantRepository(roleDb),
                idEnc,
                new IdentityUnitOfWork(roleDb),
                Substitute.For<ITenantQuotaService>(),
                new DataScopeService(internalCaller),
                internalCaller,
                CreateLocalizer()
            ).Handle(
                new CreateRoleCommand(
                    "Spoof",
                    "مزيف",
                    "t_scripe_auditor",
                    null,
                    null,
                    idEnc.Encrypt(internalTenantId),
                    10
                ),
                CancellationToken.None
            );
            createRoleRes.IsFailure.Should().BeTrue();
            createRoleRes.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
            createRoleRes.Error.Message.Should().Contain("T_SCRIPE_");
        }
    }

    // ── R3 Review Hardening: Cross-Tenant GET RowVersion, Rollback Snapshot Filter, Phosphor Green, Cascade Pool Parity, Menu Masking, Escaped CSS, Outer Transaction Boundaries ──

    [Fact]
    public async Task CrossTenantSettingsQuery_ProtectedPlatformAdmin_ReturnsSettingsRowVersionForPolicyUpdate_AndFailsClosedBeforeElevation()
    {
        var tenantId = Guid.NewGuid();
        var encryptedId = "enc-cross-tenant";
        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt(encryptedId).Returns(tenantId);

        var platformAdmin = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithId(Guid.NewGuid())
            .WithPermissions("tenants.view", "tenant_security_policy.update");

        var settings = new TenantSettings
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PasswordMinLength = 10,
        };
        settings.AdvanceRowVersion();
        var tenantWithSettings = new Tenant
        {
            Id = tenantId,
            Name = "Target Club",
            Code = "TGT",
            IsActive = true,
            Settings = settings,
        };
        var settingsRv = settings.RowVersion!.ToArray();
        var tenantRv = tenantWithSettings.RowVersion!.ToArray();
        tenantRv.Should().NotEqual(settingsRv);

        // Simulates PostgreSQL RLS hiding StrictTenant TenantSettings when queried WITHOUT PlatformCrossTenant elevation
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(_ =>
                RlsElevationScope.AmbientReason == RlsElevationReason.PlatformCrossTenant
                    ? tenantWithSettings
                    : new Tenant
                    {
                        Id = tenantId,
                        Name = "Target Club",
                        Code = "TGT",
                        IsActive = true,
                        Settings = null,
                    }
            );

        var secPolicySvc = Substitute.For<ISecurityPolicyService>();
        secPolicySvc
            .GetEffectiveTenantSettingsAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(settings);
        secPolicySvc
            .GetEffectivePolicyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(CreateDefaultEffectivePolicy(tenantId));

        // 1. Out-of-scope admin MUST be refused BEFORE any cross-tenant RLS elevation occurs
        var denyScope = Substitute.For<IDataScopeService>();
        denyScope
            .GetAccessibleTenantIdsAsync("tenants.view", Arg.Any<CancellationToken>())
            .Returns(Array.Empty<Guid>());
        var elevationSpy = Substitute.For<IRlsElevationScope>();

        var deniedRes = await new GetTenantSettingsQueryHandler(
            tenantRepo,
            secPolicySvc,
            idEnc,
            denyScope,
            platformAdmin,
            CreateLocalizer(),
            elevationSpy
        ).Handle(new GetTenantSettingsQuery(encryptedId), CancellationToken.None);

        deniedRes.IsFailure.Should().BeTrue();
        deniedRes.Error.Code.Should().Be(ErrorCodes.NotFound);
        elevationSpy.DidNotReceive().Begin(Arg.Any<RlsElevationReason>(), Arg.Any<string>());
        await tenantRepo
            .DidNotReceive()
            .GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>());

        // 2. Authorized platform admin receives TenantSettings.RowVersion (NOT Tenant.RowVersion) and succeeds on follow-up policy PATCH
        var fullScope = Substitute.For<IDataScopeService>();
        fullScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);

        var getRes = await new GetTenantSettingsQueryHandler(
            tenantRepo,
            secPolicySvc,
            idEnc,
            fullScope,
            platformAdmin,
            CreateLocalizer(),
            new RlsElevationScope()
        ).Handle(new GetTenantSettingsQuery(encryptedId), CancellationToken.None);

        getRes.IsSuccess.Should().BeTrue();
        getRes.Value!.RowVersion.Should().Equal(settingsRv);
        getRes.Value!.RowVersion.Should().NotEqual(tenantRv);

        var policyHandler = new UpdateTenantSecurityPolicyCommandHandler(
            tenantRepo,
            fullScope,
            Substitute.For<IIdentityUnitOfWork>(),
            platformAdmin,
            CreateLocalizer(),
            rlsElevation: new RlsElevationScope()
        );
        var staleWithTenantRv = await policyHandler.Handle(
            new UpdateTenantSecurityPolicyCommand(
                tenantId,
                PasswordMinLength: 14,
                RowVersion: tenantRv
            ),
            CancellationToken.None
        );
        staleWithTenantRv.IsFailure.Should().BeTrue();
        staleWithTenantRv.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);

        var okPolicyRes = await policyHandler.Handle(
            new UpdateTenantSecurityPolicyCommand(
                tenantId,
                PasswordMinLength: 14,
                RowVersion: getRes.Value.RowVersion
            ),
            CancellationToken.None
        );
        okPolicyRes.IsSuccess.Should().BeTrue();
        settings.PasswordMinLength.Should().Be(14);
        tenantWithSettings.RowVersion.Should().Equal(tenantRv);
    }

    [Fact]
    public async Task BrandingRollback_IgnoresSafeModeAndPresetAuditEntries_AndRestoresMatchingPublishSnapshot()
    {
        await using var harness = await CreateHarnessAsync();
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var sysAdminId = Guid.NewGuid();
        var idEnc = CreatePassthroughEncryption();
        const string originalLiveBranding = """{"headline":"Original Live"}""";
        const string publishedV2Branding = """{"headline":"Published V2"}""";

        harness.SeedContext.Tenants.Add(
            new Tenant
            {
                Id = tenantId,
                Name = "Rollback Club",
                Code = "RBC",
                IsActive = true,
                Settings = new TenantSettings
                {
                    TenantId = tenantId,
                    SettingsVersion = 1,
                    LoginBrandingJson = publishedV2Branding,
                    DashboardThemeJson = """{"colorTheme":"blue"}""",
                },
            }
        );
        harness.SeedContext.Admins.AddRange(
            new Admin
            {
                Id = adminId,
                TenantId = tenantId,
                Username = "rb_admin",
                Email = "rb_admin@test.local",
                PasswordHash = "H",
                IsActive = true,
            },
            new Admin
            {
                Id = sysAdminId,
                TenantId = null,
                Username = "rb_sys",
                Email = "rb_sys@test.local",
                PasswordHash = "H",
                IsActive = true,
            }
        );
        var presetId = Guid.NewGuid();
        harness.SeedContext.DashboardPresets.Add(
            new DashboardPreset
            {
                Id = presetId,
                Name = "Clean Slate",
                Slug = "clean-slate",
                TenantId = tenantId,
                CreatedByAdminId = adminId,
                IsSystem = false,
                IsActive = true,
                ThemeDataJson = """{"colorTheme":"slate"}""",
            }
        );
        // Record a real publish snapshot at version 1 whose PreviousValueJson was null (fresh publish),
        // then simulate preset-apply bumping version to 2 and ToggleSafeMode logging version 2 with null PreviousValueJson.
        harness.SeedContext.SettingsAuditLogs.Add(
            new SettingsAuditLog
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ChangedByAdminId = adminId,
                ChangeType = "publish",
                PreviousValueJson = originalLiveBranding,
                NewValueJson = publishedV2Branding,
                VersionNumber = 3,
                ChangedAt = DateTime.UtcNow.AddMinutes(-5),
            }
        );
        await harness.SeedContext.SaveChangesAsync();
        harness.SeedContext.ChangeTracker.Clear();

        var tenantCaller = FakeCurrentUser
            .Authenticated()
            .WithId(adminId)
            .ForTenant(tenantId)
            .WithPermissions("branding.manage", "tenant_settings.update");
        var platformCaller = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithId(sysAdminId)
            .WithPermissions("system_settings.update", "tenants.update");

        var fc = Substitute.For<IFeatureChecker>();
        fc.IsEnabledAsync(
                tenantId,
                "Identity.DashboardBuilder.Presets.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        // Step 1: Preset apply increments SettingsVersion to 2 with "preset-apply"
        await using (var db = harness.CreateEnforcedContext(tenantCaller))
        {
            var presetRes = await new ApplyDashboardPresetCommandHandler(
                new CustomizationRepository(db),
                new TenantRepository(db),
                idEnc,
                new IdentityUnitOfWork(db),
                tenantCaller,
                CreateLocalizer(),
                fc
            ).Handle(
                new ApplyDashboardPresetCommand(idEnc.Encrypt(presetId)),
                CancellationToken.None
            );
            presetRes
                .IsSuccess.Should()
                .BeTrue(
                    presetRes.IsFailure
                        ? $"{presetRes.Error.Code}: {presetRes.Error.Message}"
                        : string.Empty
                );
        }

        // Step 2: Platform admin toggles safe mode at the same SettingsVersion (2) -> writes "safe-mode-on" with PreviousValueJson = null
        await using (var sysDb = harness.CreateEnforcedContext(platformCaller))
        {
            var safeRes = await new ToggleSafeModeCommandHandler(
                new TenantRepository(sysDb),
                new CustomizationRepository(sysDb),
                idEnc,
                new IdentityUnitOfWork(sysDb),
                platformCaller,
                CreateLocalizer(),
                new RlsElevationScope()
            ).Handle(
                new ToggleSafeModeCommand(idEnc.Encrypt(tenantId), Enable: true),
                CancellationToken.None
            );
            safeRes.IsSuccess.Should().BeTrue();
        }

        // Step 3: Rolling back version 2 must reject (VERSION_NOT_FOUND) and MUST NOT wipe LoginBrandingJson to null
        await using (var rbDb = harness.CreateEnforcedContext(tenantCaller))
        {
            var rbV2 = await new RollbackTenantSettingsCommandHandler(
                new TenantRepository(rbDb),
                new CustomizationRepository(rbDb),
                new IdentityUnitOfWork(rbDb),
                tenantCaller,
                CreateLocalizer()
            ).Handle(new RollbackTenantSettingsCommand(2), CancellationToken.None);
            rbV2.IsFailure.Should().BeTrue();
            rbV2.Error.Code.Should().Be("VERSION_NOT_FOUND");
        }

        var preserved = await harness
            .SeedContext.TenantSettings.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(s => s.TenantId == tenantId);
        preserved.LoginBrandingJson.Should().Be(publishedV2Branding);

        // Step 4: Even with a "safe-mode-off" audit row at version 3 alongside the earlier "publish" row at version 3,
        // rollback selects the "publish" snapshot and restores originalLiveBranding cleanly.
        harness.SeedContext.SettingsAuditLogs.Add(
            new SettingsAuditLog
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ChangedByAdminId = sysAdminId,
                ChangeType = "safe-mode-off",
                PreviousValueJson = null,
                NewValueJson = null,
                VersionNumber = 3,
                ChangedAt = DateTime.UtcNow,
            }
        );
        await harness.SeedContext.SaveChangesAsync();
        harness.SeedContext.ChangeTracker.Clear();

        await using (var rbDb3 = harness.CreateEnforcedContext(tenantCaller))
        {
            var rbV3 = await new RollbackTenantSettingsCommandHandler(
                new TenantRepository(rbDb3),
                new CustomizationRepository(rbDb3),
                new IdentityUnitOfWork(rbDb3),
                tenantCaller,
                CreateLocalizer()
            ).Handle(new RollbackTenantSettingsCommand(3), CancellationToken.None);
            rbV3.IsSuccess.Should().BeTrue();
        }

        var rolledBack = await harness
            .SeedContext.TenantSettings.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(s => s.TenantId == tenantId);
        rolledBack.LoginBrandingJson.Should().Be(originalLiveBranding);
    }

    [Fact]
    public async Task BuiltInPhosphorGreenTheme_SeedAndBackfillNormalizeCustomCss_AndApplyCleanly()
    {
        await using var harness = await CreateHarnessAsync();
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();

        harness.SeedContext.Tenants.Add(
            new Tenant
            {
                Id = tenantId,
                Name = "CRT Club",
                Code = "CRT",
                IsActive = true,
                Settings = new TenantSettings { TenantId = tenantId },
            }
        );
        harness.SeedContext.Admins.Add(
            new Admin
            {
                Id = adminId,
                TenantId = tenantId,
                Username = "crt_admin",
                Email = "crt@test.local",
                PasswordHash = "H",
                IsActive = true,
            }
        );
        await harness.SeedContext.SaveChangesAsync();
        harness.SeedContext.ChangeTracker.Clear();

        using (SeedingScope.Begin())
        {
            await LoginThemeSeeder.SeedIfEmptyAsync(
                harness.SeedContext,
                NullLogger.Instance,
                CancellationToken.None
            );
        }

        var builtInThemes = await harness
            .SeedContext.LoginThemes.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(t => t.IsSystem)
            .ToListAsync();
        builtInThemes.Should().NotBeEmpty();
        builtInThemes
            .Should()
            .OnlyContain(t =>
                t.ThemeDataJson != null
                && !t.ThemeDataJson.Contains("customCss", StringComparison.OrdinalIgnoreCase)
                && !t.ThemeDataJson.Contains("custom_css", StringComparison.OrdinalIgnoreCase)
            );

        var phosphor = builtInThemes.Single(t => t.Slug == "phosphor-green");
        harness.SeedContext.LoginThemePurchases.Add(
            new LoginThemePurchase
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                LoginThemeId = phosphor.Id,
                PurchasedByAdminId = adminId,
                PaidAmount = phosphor.Price ?? 39m,
                Currency = "USD",
                TransactionRef = "manual-grant",
                PurchasedAt = DateTime.UtcNow,
            }
        );
        await harness.SeedContext.SaveChangesAsync();
        harness.SeedContext.ChangeTracker.Clear();

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(adminId)
            .ForTenant(tenantId)
            .WithPermissions("branding.manage", "tenant_settings.update");
        var themeFc = Substitute.For<IFeatureChecker>();
        themeFc.GetTenantTierLevelAsync(tenantId, Arg.Any<CancellationToken>()).Returns(1);

        // Fresh seeded phosphor-green applies cleanly under ApplyThemeCommandHandler
        await using (var applyDb = harness.CreateEnforcedContext(caller))
        {
            var freshApply = await new ApplyThemeCommandHandler(
                new LoginThemeRepository(applyDb),
                new TenantRepository(applyDb),
                caller,
                new IdentityUnitOfWork(applyDb),
                themeFc,
                new RlsElevationScope()
            ).Handle(new ApplyThemeCommand("phosphor-green"), CancellationToken.None);
            freshApply
                .IsSuccess.Should()
                .BeTrue(
                    freshApply.IsFailure
                        ? $"{freshApply.Error.Code}: {freshApply.Error.Message}"
                        : string.Empty
                );
        }

        // Legacy DB row carrying pre-remediation phosphor-green customCss is repaired by IdentityTenantBackfillSeeder
        var trackedPhosphor = await harness
            .SeedContext.LoginThemes.IgnoreQueryFilters()
            .SingleAsync(t => t.Id == phosphor.Id);
        trackedPhosphor.ThemeDataJson =
            """{"headline":"> LOGIN_","customCss":"input { font-family: VT323, monospace !important; text-transform: uppercase; } button { font-family: VT323, monospace !important; text-transform: uppercase; letter-spacing: 2px; }","tokens":{"font.body":"VT323"}}""";
        await harness.SeedContext.SaveChangesAsync();
        harness.SeedContext.ChangeTracker.Clear();

        using (SeedingScope.Begin())
        {
            await IdentityTenantBackfillSeeder.EnsureAsync(
                harness.SeedContext,
                NullLogger.Instance,
                CancellationToken.None
            );
        }

        var repairedPhosphor = await harness
            .SeedContext.LoginThemes.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(t => t.Id == phosphor.Id);
        repairedPhosphor.ThemeDataJson.Should().NotContain("customCss");

        await using (var applyDb2 = harness.CreateEnforcedContext(caller))
        {
            var repairedApply = await new ApplyThemeCommandHandler(
                new LoginThemeRepository(applyDb2),
                new TenantRepository(applyDb2),
                caller,
                new IdentityUnitOfWork(applyDb2),
                themeFc,
                new RlsElevationScope()
            ).Handle(new ApplyThemeCommand("phosphor-green"), CancellationToken.None);
            repairedApply.IsSuccess.Should().BeTrue();
        }
    }

    [Fact]
    public async Task CascadePermissionRevocation_NeverMarksUnrelatedPermChild_AndPreservesEmptiedPoolAcrossSeederRestart()
    {
        await using var harness = await CreateHarnessAsync();
        var idEnc = CreatePassthroughEncryption();
        var parentId = Guid.NewGuid();
        var childWithoutPolicyId = Guid.NewGuid();
        var childWithOnlyPolicyId = Guid.NewGuid();

        var permSettingsUpdate = CreatePermission("tenant_settings", "update");
        var permPolicyUpdate = CreatePermission("tenant_security_policy", "update");
        var permUnrelatedX = CreatePermission("crm.widgets", "read");
        harness.SeedContext.Permissions.AddRange(
            permSettingsUpdate,
            permPolicyUpdate,
            permUnrelatedX
        );

        harness.SeedContext.Tenants.AddRange(
            new Tenant
            {
                Id = parentId,
                Code = "PAR_PERM",
                Name = "Parent Perm",
                Kind = TenantKind.Customer,
                IsActive = true,
            },
            new Tenant
            {
                Id = childWithoutPolicyId,
                ParentTenantId = parentId,
                Code = "CH_NO_POL",
                Name = "Child Without Policy",
                Kind = TenantKind.Customer,
                IsActive = true,
            },
            new Tenant
            {
                Id = childWithOnlyPolicyId,
                ParentTenantId = parentId,
                Code = "CH_ONLY_POL",
                Name = "Child Only Policy",
                Kind = TenantKind.Customer,
                IsActive = true,
            }
        );

        var roleWithoutPolicy = new Identity.Domain.Entities.Role
        {
            Id = Guid.NewGuid(),
            TenantId = childWithoutPolicyId,
            Code = "CH_NO_POL_SUPER_ADMIN",
            NameEn = "Child 1 Admin",
            NameAr = "مشرف 1",
            IsTenantSuperAdmin = true,
            IsActive = true,
        };
        var roleWithOnlyPolicy = new Identity.Domain.Entities.Role
        {
            Id = Guid.NewGuid(),
            TenantId = childWithOnlyPolicyId,
            Code = "CH_ONLY_POL_SUPER_ADMIN",
            NameEn = "Child 2 Admin",
            NameAr = "مشرف 2",
            IsTenantSuperAdmin = true,
            IsActive = true,
        };
        harness.SeedContext.Roles.AddRange(roleWithoutPolicy, roleWithOnlyPolicy);

        harness.SeedContext.TenantPermissions.AddRange(
            // Parent owns all three so it can revoke both permUnrelatedX and permPolicyUpdate together
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = parentId,
                PermissionId = permSettingsUpdate.Id,
                AssignedAt = DateTime.UtcNow,
                IsActive = true,
            },
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = parentId,
                PermissionId = permPolicyUpdate.Id,
                AssignedAt = DateTime.UtcNow,
                IsActive = true,
            },
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = parentId,
                PermissionId = permUnrelatedX.Id,
                AssignedAt = DateTime.UtcNow,
                IsActive = true,
            },
            // Child 1 holds tenant_settings.update + permX (never held tenant_security_policy.update)
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = childWithoutPolicyId,
                PermissionId = permSettingsUpdate.Id,
                AssignedAt = DateTime.UtcNow,
                IsActive = true,
            },
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = childWithoutPolicyId,
                PermissionId = permUnrelatedX.Id,
                AssignedAt = DateTime.UtcNow,
                IsActive = true,
            },
            // Child 2 holds ONLY tenant_security_policy.update -> cascade empties its pool completely
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = childWithOnlyPolicyId,
                PermissionId = permPolicyUpdate.Id,
                AssignedAt = DateTime.UtcNow,
                IsActive = true,
            }
        );
        await harness.SeedContext.SaveChangesAsync();
        harness.SeedContext.ChangeTracker.Clear();

        var platformAdmin = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithId(Guid.NewGuid())
            .WithPermissions("tenants.update");

        var platformScopeAll = Substitute.For<IDataScopeService>();
        platformScopeAll
            .GetAccessibleTenantIdsAsync("tenants.update", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);

        await using (var updateDb = harness.CreateEnforcedContext(platformAdmin))
        {
            var permRes = await new UpdateTenantPermissionsCommandHandler(
                new TenantRepository(updateDb),
                new PermissionRepository(updateDb),
                new TenantPermissionRepository(updateDb),
                new RolePermissionRepository(updateDb),
                idEnc,
                new IdentityUnitOfWork(updateDb),
                platformScopeAll,
                platformAdmin,
                Substitute.For<IAuditService>(),
                Substitute.For<IAdminPermissionCache>(),
                Substitute.For<AstraFlow.Mediator.IPublisher>(),
                CreateLocalizer(),
                rlsElevation: new RlsElevationScope()
            ).Handle(
                new UpdateTenantPermissionsCommand(
                    idEnc.Encrypt(parentId),
                    [idEnc.Encrypt(permSettingsUpdate.Id)]
                ),
                CancellationToken.None
            );
            permRes.IsSuccess.Should().BeTrue();
        }

        // #4933207418: Child 1 never held tenant_security_policy.update, so cascade removal of permX must NOT mark it reconciled
        var rolloutMarkerTenants = await harness
            .SeedContext.AuditLogs.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.EventType == RoleAndAdminSeeder.SecurityPolicyRolloutEventType)
            .Select(a => a.TenantId)
            .ToListAsync();
        rolloutMarkerTenants.Should().NotContain(childWithoutPolicyId);
        rolloutMarkerTenants.Should().Contain(childWithOnlyPolicyId);

        // Run RoleAndAdminSeeder.SyncAsync on restart:
        // 1. Child 1 (has tenant_settings.update and no rollout marker) receives tenant_security_policy.update cleanly
        // 2. Child 2 (emptied pool + rollout marker) preserves EMPTY TenantPermission and RolePermission pools (never restores nonPlatformPermissions!)
        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Hash(Arg.Any<string>()).Returns(ci => $"H::{ci.Arg<string>()}");
        var cfg = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["SeedDatabase:SuperAdminInitialPassword"] = "BootstrapPass!2026#",
                }
            )
            .Build();
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(Environments.Development);

        using (SeedingScope.Begin())
        {
            await RoleAndAdminSeeder.SyncAsync(
                harness.SeedContext,
                hasher,
                [permSettingsUpdate, permPolicyUpdate, permUnrelatedX],
                NullLogger.Instance,
                CancellationToken.None,
                configuration: cfg,
                hostEnvironment: env
            );
        }

        var child1FinalPerms = await harness
            .SeedContext.TenantPermissions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(tp => tp.TenantId == childWithoutPolicyId && !tp.IsDeleted)
            .Select(tp => tp.PermissionId)
            .ToListAsync();
        child1FinalPerms.Should().Contain(permSettingsUpdate.Id);
        child1FinalPerms.Should().Contain(permPolicyUpdate.Id);
        child1FinalPerms.Should().NotContain(permUnrelatedX.Id);

        var child2FinalTenantPerms = await harness
            .SeedContext.TenantPermissions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(tp => tp.TenantId == childWithOnlyPolicyId && !tp.IsDeleted)
            .ToListAsync();
        child2FinalTenantPerms.Should().BeEmpty();

        var child2FinalRolePerms = await harness
            .SeedContext.RolePermissions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(rp => rp.RoleId == roleWithOnlyPolicy.Id && !rp.IsDeleted)
            .ToListAsync();
        child2FinalRolePerms.Should().BeEmpty();
    }

    [Fact]
    public async Task MenuOverrides_NullParentPersonalMaskingAndMaskDeletion_DetectExposedCycles()
    {
        await using var harness = await CreateHarnessAsync();
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var workspaceId = Guid.NewGuid();
        var itemA = Guid.NewGuid();
        var itemB = Guid.NewGuid();

        harness.SeedContext.Tenants.Add(
            new Tenant
            {
                Id = tenantId,
                Name = "Mask Cycle Club",
                Code = "MCC",
                IsActive = true,
            }
        );
        harness.SeedContext.Workspaces.Add(
            new Workspace
            {
                Id = workspaceId,
                Key = "mcc-admin",
                NameEn = "Admin",
                NameAr = "إدارة",
                IsActive = true,
            }
        );
        // Base graph: A -> B, B -> root
        harness.SeedContext.MenuItems.AddRange(
            new MenuItem
            {
                Id = itemB,
                WorkspaceId = workspaceId,
                Slug = "b",
                NameEn = "B",
                NameAr = "ب",
                ParentMenuItemId = null,
                IsActive = true,
            },
            new MenuItem
            {
                Id = itemA,
                WorkspaceId = workspaceId,
                Slug = "a",
                NameEn = "A",
                NameAr = "أ",
                ParentMenuItemId = itemB,
                IsActive = true,
            }
        );
        await harness.SeedContext.SaveChangesAsync();
        harness.SeedContext.ChangeTracker.Clear();

        var tenantAdmin = FakeCurrentUser
            .Authenticated()
            .WithId(adminId)
            .ForTenant(tenantId)
            .WithPermissions("menus.customize", "menus.customize_tenant");

        // Save tenant override: A -> root (Guid.Empty), then personal override: B -> A
        Guid personalRenameId;
        await using (var setupDb = harness.CreateEnforcedContext(tenantAdmin))
        {
            var saveHandler = new SaveMenuOverrideCommandHandler(
                new TenantMenuOverrideRepository(setupDb),
                new MenuItemRepository(setupDb),
                tenantAdmin,
                new IdentityUnitOfWork(setupDb),
                CreateLocalizer()
            );
            var tenantSave = await saveHandler.Handle(
                new SaveMenuOverrideCommand(
                    itemA,
                    MenuOverrideScope.Tenant,
                    "Tenant A",
                    null,
                    null,
                    Guid.Empty,
                    false
                ),
                CancellationToken.None
            );
            tenantSave.IsSuccess.Should().BeTrue();

            var personalB = await saveHandler.Handle(
                new SaveMenuOverrideCommand(
                    itemB,
                    MenuOverrideScope.User,
                    "Personal B",
                    null,
                    null,
                    itemA,
                    false
                ),
                CancellationToken.None
            );
            personalB.IsSuccess.Should().BeTrue();

            // #4933207355: Saving personal A with ParentMenuItemIdOverride = null masks Tenant A -> root, exposing base A -> B (A <-> B cycle)
            var maskingSave = await saveHandler.Handle(
                new SaveMenuOverrideCommand(
                    itemA,
                    MenuOverrideScope.User,
                    "Masked A Rename",
                    null,
                    null,
                    null,
                    false
                ),
                CancellationToken.None
            );
            maskingSave.IsFailure.Should().BeTrue();
            maskingSave.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        }

        // Arch Minor #2 (delete masking):
        // Suppose personal A(Parent=Guid.Empty) cleanly masks a tenant A(Parent=itemB) override while personal B(Parent=itemA) is active.
        // Deleting personal A (or removing a null-parent masking row) exposes tenant A -> B -> A and must be refused!
        await using (var delSetupDb = harness.CreateEnforcedContext(tenantAdmin))
        {
            var tenantAOv = await delSetupDb.TenantMenuOverrides.SingleAsync(o =>
                o.TenantId == tenantId
                && o.Scope == MenuOverrideScope.Tenant
                && o.MenuItemId == itemA
            );
            tenantAOv.ParentMenuItemIdOverride = itemB;

            // Create personal A(Parent=null) masking the tenant cycle ONLY if base A were root:
            // Set base A -> null first while tenant A -> B is masked by personal A(Parent=Guid.Empty), then swap tenant A vs personal rename
            var personalRename = new TenantMenuOverride
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                AdminId = adminId,
                MenuItemId = itemA,
                Scope = MenuOverrideScope.User,
                NameEnOverride = "Safe Root Mask",
                ParentMenuItemIdOverride = null,
            };
            delSetupDb.TenantMenuOverrides.Add(personalRename);
            await delSetupDb.SaveChangesAsync();
            personalRenameId = personalRename.Id;
        }

        // Adjust base item A parent to null so personal A(Parent=null) yields acyclic root (masking cyclic tenant A -> B with personal B -> A)
        var baseItemA = await harness.SeedContext.MenuItems.SingleAsync(m => m.Id == itemA);
        baseItemA.ParentMenuItemId = null;
        await harness.SeedContext.SaveChangesAsync();
        harness.SeedContext.ChangeTracker.Clear();

        await using (var deleteDb = harness.CreateEnforcedContext(tenantAdmin))
        {
            var delRes = await new DeleteMenuOverrideCommandHandler(
                new TenantMenuOverrideRepository(deleteDb),
                tenantAdmin,
                new IdentityUnitOfWork(deleteDb),
                CreateLocalizer(),
                menuItemRepository: new MenuItemRepository(deleteDb)
            ).Handle(new DeleteMenuOverrideCommand(personalRenameId), CancellationToken.None);

            delRes.IsFailure.Should().BeTrue();
            delRes.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        }
    }

    [Fact]
    public async Task EscapedLegacyCustomCssKey_NormalizesWhenEmpty_AndStillRejectsUnsafeCssValues()
    {
        // #4933207381: \u0043ss escapes must not bypass empty customCss cleanup in BrandingJsonSanitizer or IdentityTenantBackfillSeeder
        const string escapedEmptyJson = """{"headline":"Hello","custom\u0043ss":""}""";
        const string escapedEvilJson =
            """{"headline":"Hello","custom\u0043ss":"body{display:none}"}""";

        var normalizedEmpty = BrandingJsonSanitizer.StripEmptyLegacyCustomCss(escapedEmptyJson);
        normalizedEmpty.Should().NotBeNull();
        normalizedEmpty!
            .Contains("customCss", StringComparison.OrdinalIgnoreCase)
            .Should()
            .BeFalse();
        BrandingJsonSanitizer
            .ValidateAndSanitizeObjectJson(normalizedEmpty, "DraftBrandingJson", 5000)
            .IsValid.Should()
            .BeTrue();

        var preservedEvil = BrandingJsonSanitizer.StripEmptyLegacyCustomCss(escapedEvilJson);
        BrandingJsonSanitizer
            .ValidateAndSanitizeObjectJson(preservedEvil, "DraftBrandingJson", 5000)
            .IsValid.Should()
            .BeFalse();

        await using var harness = await CreateHarnessAsync();
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var emptyThemeId = Guid.NewGuid();
        harness.SeedContext.Tenants.Add(
            new Tenant
            {
                Id = tenantId,
                Name = "Escaped Club",
                Code = "ESC",
                IsActive = true,
                Settings = new TenantSettings
                {
                    TenantId = tenantId,
                    DraftBrandingJson = escapedEmptyJson,
                },
            }
        );
        harness.SeedContext.Admins.Add(
            new Admin
            {
                Id = adminId,
                TenantId = tenantId,
                Username = "esc_admin",
                Email = "esc@test.local",
                PasswordHash = "H",
                IsActive = true,
            }
        );
        harness.SeedContext.LoginThemes.Add(
            new LoginTheme
            {
                Id = emptyThemeId,
                Name = "Escaped Theme",
                Slug = "escaped-theme",
                IsFree = true,
                IsActive = true,
                IsSystem = true,
                ThemeDataJson = escapedEmptyJson,
            }
        );
        await harness.SeedContext.SaveChangesAsync();
        harness.SeedContext.ChangeTracker.Clear();

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(adminId)
            .ForTenant(tenantId)
            .WithPermissions("branding.manage");
        await using (var pubDb = harness.CreateEnforcedContext(caller))
        {
            var pubRes = await new PublishTenantBrandingCommandHandler(
                new TenantRepository(pubDb),
                new CustomizationRepository(pubDb),
                new IdentityUnitOfWork(pubDb),
                caller,
                CreateLocalizer()
            ).Handle(new PublishTenantBrandingCommand(0), CancellationToken.None);
            pubRes.IsSuccess.Should().BeTrue();
        }

        using (SeedingScope.Begin())
        {
            await IdentityTenantBackfillSeeder.EnsureAsync(
                harness.SeedContext,
                NullLogger.Instance,
                CancellationToken.None
            );
        }

        var repairedEscapedTheme = await harness
            .SeedContext.LoginThemes.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(t => t.Id == emptyThemeId);
        repairedEscapedTheme.ThemeDataJson.Should().NotContain("customCss");
        repairedEscapedTheme.ThemeDataJson.Should().NotContain("\\u0043");
    }

    [Fact]
    public async Task IdempotencyOuterTransaction_HoldsPresetQuotaLockUntilCommit_AndDefersSecurityPolicyAuditUntilCommit()
    {
        // Part 1 (#4933207301 / #60cc86e7): Security policy immediate audit must NOT execute if outer IdempotencyBehavior tx rolls back,
        // and MUST execute after outer IdempotencyBehavior tx commits cleanly.
        await using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(adminId)
            .ForTenant(tenantId)
            .WithPermissions("tenant_security_policy.update", "tenant_settings.update");

        var failCommitInterceptor = new FailCommitTransactionInterceptor { ShouldFail = true };
        var schemaOptions = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .Options;
        await using (
            var seedDb = new SqlServerIdentityDbContext(
                schemaOptions,
                new DatabaseOptions { Provider = "Sqlite" },
                FakeCurrentUser.SystemProtectedAdmin().WithId(Guid.NewGuid())
            )
        )
        {
            await seedDb.Database.EnsureCreatedAsync();
            seedDb.Tenants.Add(
                new Tenant
                {
                    Id = tenantId,
                    Name = "Idem Tx Club",
                    Code = "ITC",
                    IsActive = true,
                    Settings = new TenantSettings
                    {
                        TenantId = tenantId,
                        PasswordMinLength = 8,
                        DashboardThemeJson = """{"colorTheme":"blue"}""",
                    },
                }
            );
            seedDb.Admins.Add(
                new Admin
                {
                    Id = adminId,
                    TenantId = tenantId,
                    Username = "itc_admin",
                    Email = "itc@test.local",
                    PasswordHash = "H",
                    IsActive = true,
                }
            );
            await seedDb.SaveChangesAsync();
        }

        var auditService = Substitute.For<IAuditService>();
        auditService
            .WriteCommittedEntityChangeAsync(Arg.Any<AuditLog>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        static async Task<Result> RunPolicyThroughIdempotencyAsync(
            SqliteConnection sharedConn,
            ICurrentUser user,
            IAuditService audit,
            string key,
            int targetMinLength,
            IInterceptor? receiptInterceptor
        )
        {
            var optsBuilder = new DbContextOptionsBuilder<SqlServerIdentityDbContext>().UseSqlite(
                sharedConn
            );
            if (receiptInterceptor is not null)
            {
                optsBuilder.AddInterceptors(receiptInterceptor);
            }

            await using var txDb = new SqlServerIdentityDbContext(
                optsBuilder.Options,
                new DatabaseOptions { Provider = "Sqlite" },
                user
            );
            var services = new ServiceCollection();
            services.AddSingleton(txDb);
            services.AddSingleton<IdentityDbContext>(txDb);
            services.AddModuleReceiptContext<SqlServerIdentityDbContext>("Identity");
            services.AddScoped<IModuleDbContextResolver, ModuleDbContextResolver>();
            services.AddSingleton(user);
            services.AddSingleton<IRlsElevationScope>(new RlsElevationScope());
            services.AddSingleton<IIdempotencyContext>(new IdempotencyContext());
            services.AddSingleton<IHttpContextAccessor>(new HttpContextAccessor());
            services.AddSingleton<ICacheService>(new ConfigurableTestCacheService());
            services.AddLogging();

            await using var sp = services.BuildServiceProvider();
            var behavior = new IdempotencyBehavior<
                UpdateCurrentTenantSecurityPolicyCommand,
                Result
            >(
                sp,
                NullLogger<
                    IdempotencyBehavior<UpdateCurrentTenantSecurityPolicyCommand, Result>
                >.Instance
            );

            var currentRv = (
                await txDb
                    .TenantSettings.AsNoTracking()
                    .SingleAsync(s => s.TenantId == user.TenantId)
            ).RowVersion;
            var cmd = new UpdateCurrentTenantSecurityPolicyCommand(
                PasswordMinLength: targetMinLength,
                RowVersion: currentRv
            )
            {
                IdempotencyKey = key,
            };

            var handler = new UpdateCurrentTenantSecurityPolicyCommandHandler(
                new TenantRepository(txDb),
                user,
                new IdentityUnitOfWork(txDb),
                CreateLocalizer(),
                auditService: audit,
                customizationRepository: new CustomizationRepository(txDb),
                rlsElevation: new RlsElevationScope()
            );

            return await behavior.Handle(
                cmd,
                () => handler.Handle(cmd, CancellationToken.None),
                CancellationToken.None
            );
        }

        // Force failure RIGHT AT CommitAsync AFTER receipt persistence -> rollback MUST suppress immediate audit & outbox
        var rollbackAct = async () =>
            await RunPolicyThroughIdempotencyAsync(
                conn,
                caller,
                auditService,
                "policy-rollback-key",
                14,
                failCommitInterceptor
            );
        await rollbackAct.Should().ThrowAsync<InvalidOperationException>();

        await auditService
            .DidNotReceive()
            .WriteCommittedEntityChangeAsync(Arg.Any<AuditLog>(), Arg.Any<CancellationToken>());

        await using (
            var checkDb = new SqlServerIdentityDbContext(
                schemaOptions,
                new DatabaseOptions { Provider = "Sqlite" },
                caller
            )
        )
        {
            var settingsAfterRollback = await checkDb
                .TenantSettings.AsNoTracking()
                .SingleAsync(s => s.TenantId == tenantId);
            settingsAfterRollback.PasswordMinLength.Should().Be(8);
            var outboxAfterRollback = await checkDb
                .Set<OutboxMessage>()
                .AsNoTracking()
                .CountAsync();
            outboxAfterRollback.Should().Be(0);
        }

        // Clean retry commits -> immediate audit must NOT run after receipt persistence before CommitAsync,
        // and MUST execute strictly once CommitAsync completes.
        failCommitInterceptor.ShouldFail = false;
        var auditPauseInterceptor = new PauseModifiedReceiptSaveChangesInterceptor();
        using var commitCts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        Task<Result> commitTask = Task.FromResult(Result.Failure(Error.Problem("UNSET", "Unset")));
        try
        {
            commitTask = RunPolicyThroughIdempotencyAsync(
                conn,
                caller,
                auditService,
                "policy-rollback-key",
                14,
                auditPauseInterceptor
            );
            var reachedAuditPause = await Task.WhenAny(
                    auditPauseInterceptor.PausedBeforeCommit,
                    commitTask
                )
                .WaitAsync(commitCts.Token);
            if (reachedAuditPause == commitTask)
            {
                var earlyCommitRes = await commitTask;
                throw new InvalidOperationException(
                    $"Expected commit pause after receipt save (IsSuccess={earlyCommitRes.IsSuccess}, Error={earlyCommitRes.Error?.Code}:{earlyCommitRes.Error?.Message})."
                );
            }

            await auditService
                .DidNotReceive()
                .WriteCommittedEntityChangeAsync(Arg.Any<AuditLog>(), Arg.Any<CancellationToken>());

            auditPauseInterceptor.ReleaseCommit();
            var commitRes = await commitTask.WaitAsync(commitCts.Token);
            commitRes.IsSuccess.Should().BeTrue();
        }
        finally
        {
            auditPauseInterceptor.ReleaseCommit();
        }

        await auditService
            .Received(1)
            .WriteCommittedEntityChangeAsync(
                Arg.Is<AuditLog>(a => a.TenantId == tenantId && a.IsSuccess),
                Arg.Any<CancellationToken>()
            );

        // Part 2 (#4933207290 / #2811729a): SaveDashboardPreset must retain its distributed quota lock until outer IdempotencyBehavior tx commits
        var distLock = new InMemoryDistributedLock(NullLogger<InMemoryDistributedLock>.Instance);
        var commitPauseInterceptor = new PauseModifiedReceiptSaveChangesInterceptor();

        var fc = Substitute.For<IFeatureChecker>();
        fc.IsEnabledAsync(
                tenantId,
                "Identity.DashboardBuilder.Presets.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        fc.GetLimitAsync(
                tenantId,
                "Identity.DashboardBuilder.Presets.MaxSaved",
                Arg.Any<CancellationToken>()
            )
            .Returns(1);

        var txDb1Options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .AddInterceptors(commitPauseInterceptor)
            .Options;
        await using (
            var txDb1 = new SqlServerIdentityDbContext(
                txDb1Options,
                new DatabaseOptions { Provider = "Sqlite" },
                caller
            )
        )
        {
            var services1 = new ServiceCollection();
            services1.AddSingleton(txDb1);
            services1.AddModuleReceiptContext<SqlServerIdentityDbContext>("Identity");
            services1.AddScoped<IModuleDbContextResolver, ModuleDbContextResolver>();
            services1.AddSingleton(caller);
            services1.AddSingleton<IRlsElevationScope>(new RlsElevationScope());
            services1.AddSingleton<IIdempotencyContext>(new IdempotencyContext());
            services1.AddSingleton<IHttpContextAccessor>(new HttpContextAccessor());
            services1.AddSingleton<ICacheService>(new ConfigurableTestCacheService());
            services1.AddLogging();
            await using var sp1 = services1.BuildServiceProvider();

            var presetBehavior1 = new IdempotencyBehavior<
                SaveDashboardPresetCommand,
                Result<string>
            >(
                sp1,
                NullLogger<IdempotencyBehavior<SaveDashboardPresetCommand, Result<string>>>.Instance
            );
            var presetCmd1 = new SaveDashboardPresetCommand("First Preset")
            {
                IdempotencyKey = "preset-key-1",
            };
            var presetHandler1 = new SaveDashboardPresetCommandHandler(
                new CustomizationRepository(txDb1),
                new TenantRepository(txDb1),
                CreatePassthroughEncryption(),
                new IdentityUnitOfWork(txDb1),
                caller,
                CreateLocalizer(),
                fc,
                distLock
            );

            var firstPresetTask = presetBehavior1.Handle(
                presetCmd1,
                () => presetHandler1.Handle(presetCmd1, CancellationToken.None),
                CancellationToken.None
            );

            // Handler has returned and SaveChangesAsync ran, but IdempotencyBehavior has NOT committed tx1 yet
            using var safetyCts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            Task<Result<string>> secondPresetTask = Task.FromResult(
                Result.Failure<string>(Error.Problem("UNSET", "Unset"))
            );
            try
            {
                var reachedPause = await Task.WhenAny(
                        commitPauseInterceptor.PausedBeforeCommit,
                        firstPresetTask
                    )
                    .WaitAsync(safetyCts.Token);
                if (reachedPause == firstPresetTask)
                {
                    var earlyRes = await firstPresetTask;
                    throw new InvalidOperationException(
                        $"Expected commit pause before early completion (IsSuccess={earlyRes.IsSuccess}, Error={earlyRes.Error?.Code}:{earlyRes.Error?.Message})."
                    );
                }

                await commitPauseInterceptor.PausedBeforeCommit.WaitAsync(safetyCts.Token);

                var lockResource = $"dashboard-preset:quota-lock:{tenantId:N}";
                var probeLease = await distLock.TryAcquireAsync(
                    lockResource,
                    TimeSpan.FromSeconds(5),
                    safetyCts.Token
                );
                probeLease
                    .Should()
                    .BeNull("quota lease must remain held until outer transaction commits");

                await using var db2 = new SqlServerIdentityDbContext(
                    schemaOptions,
                    new DatabaseOptions { Provider = "Sqlite" },
                    caller
                );
                var secondHandler = new SaveDashboardPresetCommandHandler(
                    new CustomizationRepository(db2),
                    new TenantRepository(db2),
                    CreatePassthroughEncryption(),
                    new IdentityUnitOfWork(db2),
                    caller,
                    CreateLocalizer(),
                    fc,
                    distLock
                );
                secondPresetTask = secondHandler.Handle(
                    new SaveDashboardPresetCommand("Second Preset"),
                    safetyCts.Token
                );
                await Task.Delay(35, safetyCts.Token);
                secondPresetTask.IsCompleted.Should().BeFalse();

                commitPauseInterceptor.ReleaseCommit();
                var res1 = await firstPresetTask.WaitAsync(safetyCts.Token);
                var res2 = await secondPresetTask.WaitAsync(safetyCts.Token);
                res1.IsSuccess.Should().BeTrue();
                res2.IsFailure.Should().BeTrue();
                res2.Error.Code.Should().Be(ErrorCodes.QuotaExceeded);
            }
            finally
            {
                commitPauseInterceptor.ReleaseCommit();
                if (!firstPresetTask.IsCompleted || !secondPresetTask.IsCompleted)
                {
                    try
                    {
                        await Task.WhenAll(firstPresetTask, secondPresetTask)
                            .WaitAsync(TimeSpan.FromSeconds(2));
                    }
                    catch
                    {
                        // Bounded cleanup drain before fixture disposal.
                    }
                }
            }
        }

        // Lock must now be cleanly released after outer commit completes
        var releasedLease = await distLock.TryAcquireAsync(
            $"dashboard-preset:quota-lock:{tenantId:N}",
            TimeSpan.FromSeconds(5),
            CancellationToken.None
        );
        releasedLease.Should().NotBeNull();
        if (releasedLease is not null)
        {
            await releasedLease.DisposeAsync();
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class ConfigurableTestCacheService(Func<string, Task>? onSetAsync = null)
        : ICacheService
    {
        private readonly ConcurrentDictionary<string, object> _store = new(StringComparer.Ordinal);

        public Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
            where T : class =>
            Task.FromResult(_store.TryGetValue(key, out var val) && val is T typed ? typed : null);

        public async Task SetAsync<T>(
            string key,
            T value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class
        {
            if (onSetAsync is not null)
            {
                await onSetAsync(key);
            }

            _store[key] = value;
        }

        public Task<bool> TryAddAsync<T>(
            string key,
            T value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class => Task.FromResult(_store.TryAdd(key, value));

        public Task<long> SetMaxAsync(
            string key,
            long value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        ) => Task.FromResult(value);

        public Task<long?> GetLongAsync(string key, CancellationToken ct = default) =>
            Task.FromResult<long?>(null);

        public Task RemoveAsync(string key, CancellationToken ct = default)
        {
            _store.TryRemove(key, out _);
            return Task.CompletedTask;
        }

        public Task RemoveByPrefixAsync(string prefix, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task<T> GetOrCreateAsync<T>(
            string key,
            Func<Task<T>> factory,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class => factory();

        public Task<bool> ExistsAsync(string key, CancellationToken ct = default) =>
            Task.FromResult(_store.ContainsKey(key));
    }

    private sealed class FailReceiptSaveChangesInterceptor : SaveChangesInterceptor
    {
        public bool ShouldFail { get; set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            if (
                ShouldFail
                && eventData.Context is not null
                && eventData
                    .Context.ChangeTracker.Entries<ModuleIdempotencyReceipt>()
                    .Any(e => e.State is EntityState.Added or EntityState.Modified)
            )
            {
                throw new InvalidOperationException(
                    "Simulated receipt persistence failure triggering outer tx rollback."
                );
            }

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private sealed class PauseModifiedReceiptSaveChangesInterceptor : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource _paused = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        private readonly TaskCompletionSource _release = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        private int _pendingModifiedReceipt;

        public Task PausedBeforeCommit => _paused.Task;

        public void ReleaseCommit() => _release.TrySetResult();

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            if (
                eventData.Context is not null
                && eventData
                    .Context.ChangeTracker.Entries<ModuleIdempotencyReceipt>()
                    .Any(e => e.State == EntityState.Modified)
            )
            {
                Interlocked.Exchange(ref _pendingModifiedReceipt, 1);
            }

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        public override async ValueTask<int> SavedChangesAsync(
            SaveChangesCompletedEventData eventData,
            int result,
            CancellationToken cancellationToken = default
        )
        {
            if (Interlocked.Exchange(ref _pendingModifiedReceipt, 0) == 1)
            {
                _paused.TrySetResult();
                await _release.Task.WaitAsync(cancellationToken);
            }

            return await base.SavedChangesAsync(eventData, result, cancellationToken);
        }
    }

    private sealed class FailCommitTransactionInterceptor : DbTransactionInterceptor
    {
        public bool ShouldFail { get; set; }

        public override ValueTask<InterceptionResult> TransactionCommittingAsync(
            DbTransaction transaction,
            TransactionEventData eventData,
            InterceptionResult result,
            CancellationToken cancellationToken = default
        )
        {
            if (ShouldFail)
            {
                throw new InvalidOperationException(
                    "Simulated commit failure triggering outer tx rollback after receipt persistence."
                );
            }

            return base.TransactionCommittingAsync(
                transaction,
                eventData,
                result,
                cancellationToken
            );
        }
    }

    [Fact]
    public async Task RollbackTenantSettings_SanitizesSnapshotBeforeRestoring_RejectsPoisonedSnapshot_AndPreservesNullOrEmptyLegacyCss()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var originalBranding = """{"primaryColor":"#112233"}""";
        var tenant = new Tenant
        {
            Id = tenantId,
            Code = "RB",
            Name = "Rollback Test",
            IsActive = true,
            Settings = new TenantSettings
            {
                TenantId = tenantId,
                LoginBrandingJson = originalBranding,
                SettingsVersion = 4,
            },
        };

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(tenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(tenant);
        var customRepo = Substitute.For<ICustomizationRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(adminId)
            .ForTenant(tenantId)
            .WithPermissions("tenant_settings.update");
        var handler = new RollbackTenantSettingsCommandHandler(
            tenantRepo,
            customRepo,
            uow,
            caller,
            CreateLocalizer()
        );

        // 1. Poisoned PreviousValueJson with non-empty customCss must be rejected without mutating Settings
        customRepo
            .GetAuditLogByVersionAsync(tenantId, 3, Arg.Any<CancellationToken>())
            .Returns(
                new SettingsAuditLog
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ChangedByAdminId = adminId,
                    ChangeType = "publish",
                    VersionNumber = 3,
                    PreviousValueJson =
                        """{"customCss":"body{display:none}","primaryColor":"#000000"}""",
                    NewValueJson = originalBranding,
                    ChangedAt = DateTime.UtcNow,
                }
            );
        var poisonedRes = await handler.Handle(
            new RollbackTenantSettingsCommand(3),
            CancellationToken.None
        );
        poisonedRes.IsFailure.Should().BeTrue();
        poisonedRes.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        tenant.Settings.LoginBrandingJson.Should().Be(originalBranding);
        tenant.Settings.SettingsVersion.Should().Be(4);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        // 2. Legacy valid snapshot containing empty customCss restores cleanly with customCss stripped
        customRepo
            .GetAuditLogByVersionAsync(tenantId, 2, Arg.Any<CancellationToken>())
            .Returns(
                new SettingsAuditLog
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ChangedByAdminId = adminId,
                    ChangeType = "publish",
                    VersionNumber = 2,
                    PreviousValueJson = """{"customCss":"","primaryColor":"#445566"}""",
                    NewValueJson = originalBranding,
                    ChangedAt = DateTime.UtcNow,
                }
            );
        var legacyRes = await handler.Handle(
            new RollbackTenantSettingsCommand(2),
            CancellationToken.None
        );
        legacyRes.IsSuccess.Should().BeTrue();
        tenant.Settings.LoginBrandingJson.Should().Be("""{"primaryColor":"#445566"}""");

        // 3. Null pre-customization snapshot restores cleanly to null
        customRepo
            .GetAuditLogByVersionAsync(tenantId, 1, Arg.Any<CancellationToken>())
            .Returns(
                new SettingsAuditLog
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ChangedByAdminId = adminId,
                    ChangeType = "publish",
                    VersionNumber = 1,
                    PreviousValueJson = null,
                    NewValueJson = """{"primaryColor":"#445566"}""",
                    ChangedAt = DateTime.UtcNow,
                }
            );
        var nullRes = await handler.Handle(
            new RollbackTenantSettingsCommand(1),
            CancellationToken.None
        );
        nullRes.IsSuccess.Should().BeTrue();
        tenant.Settings.LoginBrandingJson.Should().BeNull();

        // 4. Structured _schemaVersion:1 snapshot containing poisoned authPages/dashboardTheme rejects before mutation
        tenant.Settings.LoginBrandingJson = originalBranding;
        tenant.Settings.AuthPagesBrandingJson = """{"headline":"Safe Auth"}""";
        tenant.Settings.DashboardThemeJson = """{"sidebarStyle":"navy"}""";
        tenant.Settings.SettingsVersion = 5;
        customRepo
            .GetAuditLogByVersionAsync(tenantId, 4, Arg.Any<CancellationToken>())
            .Returns(
                new SettingsAuditLog
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ChangedByAdminId = adminId,
                    ChangeType = "publish",
                    VersionNumber = 4,
                    PreviousValueJson = """
                    {
                      "_schemaVersion": 1,
                      "scope": "tenant",
                      "loginBrandingJson": { "primaryColor": "#112233" },
                      "authPagesBrandingJson": { "headline": "<script>alert(1)</script>" },
                      "dashboardThemeJson": { "sidebarStyle": "slate" }
                    }
                    """,
                    NewValueJson = "{}",
                    ChangedAt = DateTime.UtcNow,
                }
            );
        var poisonedStructured = await handler.Handle(
            new RollbackTenantSettingsCommand(4),
            CancellationToken.None
        );
        poisonedStructured.IsFailure.Should().BeTrue();
        poisonedStructured.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        tenant.Settings.LoginBrandingJson.Should().Be(originalBranding);
        tenant.Settings.AuthPagesBrandingJson.Should().Be("""{"headline":"Safe Auth"}""");
        tenant.Settings.DashboardThemeJson.Should().Be("""{"sidebarStyle":"navy"}""");
        tenant.Settings.SettingsVersion.Should().Be(5);
    }

    [Fact]
    public async Task MenuOverrideResolution_AllowsIncrementalRepairWithUnrelatedCycles_AndStillRejectsExposedCycles()
    {
        var tenantId = Guid.NewGuid();
        var itemA = Guid.NewGuid();
        var itemB = Guid.NewGuid();
        var itemC = Guid.NewGuid();
        var itemD = Guid.NewGuid();
        var workspaceId = Guid.NewGuid();

        var menuRepo = Substitute.For<IMenuItemRepository>();
        menuRepo
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([
                new MenuItem
                {
                    Id = itemA,
                    WorkspaceId = workspaceId,
                    Slug = "a",
                    NameEn = "A",
                    NameAr = "أ",
                    IsActive = true,
                },
                new MenuItem
                {
                    Id = itemB,
                    WorkspaceId = workspaceId,
                    Slug = "b",
                    NameEn = "B",
                    NameAr = "ب",
                    IsActive = true,
                },
                new MenuItem
                {
                    Id = itemC,
                    WorkspaceId = workspaceId,
                    Slug = "c",
                    NameEn = "C",
                    NameAr = "ج",
                    IsActive = true,
                },
                new MenuItem
                {
                    Id = itemD,
                    WorkspaceId = workspaceId,
                    Slug = "d",
                    NameEn = "D",
                    NameAr = "د",
                    IsActive = true,
                },
            ]);

        var ovA = new TenantMenuOverride
        {
            Id = Guid.NewGuid(),
            MenuItemId = itemA,
            Scope = MenuOverrideScope.Tenant,
            TenantId = tenantId,
            ParentMenuItemIdOverride = itemB,
        };
        var ovB = new TenantMenuOverride
        {
            Id = Guid.NewGuid(),
            MenuItemId = itemB,
            Scope = MenuOverrideScope.Tenant,
            TenantId = tenantId,
            ParentMenuItemIdOverride = itemA,
        };
        var ovC = new TenantMenuOverride
        {
            Id = Guid.NewGuid(),
            MenuItemId = itemC,
            Scope = MenuOverrideScope.Tenant,
            TenantId = tenantId,
            ParentMenuItemIdOverride = itemD,
        };
        var ovD = new TenantMenuOverride
        {
            Id = Guid.NewGuid(),
            MenuItemId = itemD,
            Scope = MenuOverrideScope.Tenant,
            TenantId = tenantId,
            ParentMenuItemIdOverride = itemC,
        };

        var ovRepo = Substitute.For<ITenantMenuOverrideRepository>();
        ovRepo
            .GetResolvedOverridesAsync(null, tenantId, Arg.Any<CancellationToken>())
            .Returns([ovA, ovB, ovC, ovD]);
        ovRepo
            .GetActiveUserOverridesForTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns([]);

        // Incremental repair: deleting or rooting A succeeds even though unrelated cycle C<->D still exists
        var deleteBreaksA = await MenuOverrideResolutionHelper.WouldCreateParentCycleOnDeleteAsync(
            menuRepo,
            ovRepo,
            ovA,
            CancellationToken.None
        );
        deleteBreaksA.Should().BeFalse();

        var rootSaveBreaksA = await MenuOverrideResolutionHelper.WouldCreateParentCycleAsync(
            menuRepo,
            ovRepo,
            itemA,
            Guid.Empty,
            MenuOverrideScope.Tenant,
            null,
            tenantId,
            CancellationToken.None
        );
        rootSaveBreaksA.Should().BeFalse();

        // Deleting an override that exposes a cycle through fallback base parentage is still rejected
        menuRepo
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([
                new MenuItem
                {
                    Id = itemA,
                    WorkspaceId = workspaceId,
                    Slug = "a",
                    NameEn = "A",
                    NameAr = "أ",
                    ParentMenuItemId = itemB,
                    IsActive = true,
                },
                new MenuItem
                {
                    Id = itemB,
                    WorkspaceId = workspaceId,
                    Slug = "b",
                    NameEn = "B",
                    NameAr = "ب",
                    ParentMenuItemId = null,
                    IsActive = true,
                },
                new MenuItem
                {
                    Id = itemC,
                    WorkspaceId = workspaceId,
                    Slug = "c",
                    NameEn = "C",
                    NameAr = "ج",
                    IsActive = true,
                },
                new MenuItem
                {
                    Id = itemD,
                    WorkspaceId = workspaceId,
                    Slug = "d",
                    NameEn = "D",
                    NameAr = "د",
                    IsActive = true,
                },
            ]);
        var ovABreaks = new TenantMenuOverride
        {
            Id = Guid.NewGuid(),
            MenuItemId = itemA,
            Scope = MenuOverrideScope.Tenant,
            TenantId = tenantId,
            ParentMenuItemIdOverride = Guid.Empty,
        };
        ovRepo
            .GetResolvedOverridesAsync(null, tenantId, Arg.Any<CancellationToken>())
            .Returns([ovABreaks, ovB, ovC, ovD]);
        var deleteExposesFallbackCycle =
            await MenuOverrideResolutionHelper.WouldCreateParentCycleOnDeleteAsync(
                menuRepo,
                ovRepo,
                ovABreaks,
                CancellationToken.None
            );
        deleteExposesFallbackCycle.Should().BeTrue();
    }

    [Fact]
    public async Task TransactionCompletionRegistry_IsolatesSavepoints_IgnoresNonterminalFailedHook_AndResistsDisposalAndActionThrows()
    {
        await using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(adminId)
            .ForTenant(tenantId)
            .WithPermissions("tenant_security_policy.update");

        var schemaOpts = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .Options;
        await using (
            var seedDb = new SqlServerIdentityDbContext(
                schemaOpts,
                new DatabaseOptions { Provider = "Sqlite" },
                FakeCurrentUser.SystemProtectedAdmin().WithId(Guid.NewGuid())
            )
        )
        {
            await seedDb.Database.EnsureCreatedAsync();
            seedDb.Tenants.Add(
                new Tenant
                {
                    Id = tenantId,
                    Name = "Tx Hardening",
                    Code = "TXH",
                    IsActive = true,
                    Settings = new TenantSettings { TenantId = tenantId },
                }
            );
            await seedDb.SaveChangesAsync();
        }

        // 1. Savepoints discard nested post-commit actions while keeping outer actions & leases intact;
        //    failing non-owned UnitOfWork disposal must NOT drain the outer transaction;
        //    post-commit action / disposal failures must NOT convert a committed save into an exception.
        var executedActions = new List<string>();
        var throwingLease = Substitute.For<IAsyncDisposable>();
        throwingLease
            .When(l => l.DisposeAsync())
            .Throw(new InvalidOperationException("Simulated Redis lease disposal failure."));
        var healthyLeaseDisposed = 0;
        var healthyLease = Substitute.For<IAsyncDisposable>();
        healthyLease
            .DisposeAsync()
            .Returns(_ =>
            {
                Interlocked.Increment(ref healthyLeaseDisposed);
                return ValueTask.CompletedTask;
            });

        await using (
            var txDb = new SqlServerIdentityDbContext(
                schemaOpts,
                new DatabaseOptions { Provider = "Sqlite" },
                caller
            )
        )
        {
            await using var outerUow = new IdentityUnitOfWork(txDb);
            await outerUow.BeginTransactionAsync();

            TransactionCompletionRegistry
                .TryRegisterPostCommitAction(txDb, _ =>
                {
                    executedActions.Add("outer-before");
                    return Task.CompletedTask;
                })
                .Should()
                .BeTrue();
            TransactionCompletionRegistry.TryDeferDisposal(txDb, throwingLease).Should().BeTrue();
            TransactionCompletionRegistry.TryDeferDisposal(txDb, healthyLease).Should().BeTrue();

            // Disposing a non-owning UnitOfWork wrapper on the same shared DbContext MUST NOT drain outer state
            await using (var borrowedUow = new IdentityUnitOfWork(txDb))
            {
                var failedInner = await borrowedUow.ExecuteInTransactionAsync<Result>(_ =>
                {
                    borrowedUow
                        .TryRegisterPostCommitAction(_ =>
                        {
                            executedActions.Add("inner-rolled-back");
                            return Task.CompletedTask;
                        })
                        .Should()
                        .BeTrue();
                    return Task.FromResult(Result.Failure(Error.Validation("INNER_FAIL", "fail")));
                });
                failedInner.IsFailure.Should().BeTrue();
            }

            // Outer lease must still not be disposed after borrowed wrapper disposal!
            Volatile.Read(ref healthyLeaseDisposed).Should().Be(0);

            // Failing post-commit action must not block subsequent actions or fail CommitTransactionAsync
            TransactionCompletionRegistry
                .TryRegisterPostCommitAction(txDb, _ =>
                    throw new InvalidOperationException("Simulated post-commit action failure.")
                )
                .Should()
                .BeTrue();
            TransactionCompletionRegistry
                .TryRegisterPostCommitAction(txDb, _ =>
                {
                    executedActions.Add("outer-after");
                    return Task.CompletedTask;
                })
                .Should()
                .BeTrue();

            await outerUow.CommitTransactionAsync();
        }

        executedActions.Should().Equal("outer-before", "outer-after");
        Volatile.Read(ref healthyLeaseDisposed).Should().Be(1);

        // 2. Nonterminal TransactionFailed on AuditableEntityTransactionInterceptor does NOT discard audit/leases;
        //    RollbackTransactionAsync disposes _transaction even if cleanup runs; IdempotencyBehavior still releases claim.
        var auditInterceptor = new AuditableEntityInterceptor(
            new ServiceCollection()
                .BuildServiceProvider()
                .GetRequiredService<IServiceScopeFactory>()
        );
        var txInterceptor = new AuditableEntityTransactionInterceptor(auditInterceptor);
        var txOpts = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .AddInterceptors(auditInterceptor, txInterceptor)
            .Options;

        await using (
            var savepointErrDb = new SqlServerIdentityDbContext(
                txOpts,
                new DatabaseOptions { Provider = "Sqlite" },
                caller
            )
        )
        {
            await using var outerTx = await savepointErrDb.Database.BeginTransactionAsync();
            var lease = Substitute.For<IAsyncDisposable>();
            var disposed = 0;
            lease
                .DisposeAsync()
                .Returns(_ =>
                {
                    Interlocked.Increment(ref disposed);
                    return ValueTask.CompletedTask;
                });
            TransactionCompletionRegistry.TryDeferDisposal(savepointErrDb, lease).Should().BeTrue();

            // Simulate nonterminal savepoint error notification while outer transaction remains open
            var eventDef = Substitute.For<EventDefinitionBase>(
                Substitute.For<ILoggingOptions>(),
                RelationalEventId.TransactionError,
                LogLevel.Error,
                "TransactionError"
            );
            var realErrorData = new TransactionErrorEventData(
                eventDef,
                (_, _) => "Simulated nonterminal savepoint error.",
                outerTx.GetDbTransaction(),
                savepointErrDb,
                outerTx.TransactionId,
                Guid.NewGuid(),
                async: true,
                action: "Rollback",
                exception: new InvalidOperationException("savepoint"),
                startTime: DateTimeOffset.UtcNow,
                duration: TimeSpan.FromMilliseconds(1)
            );
            realErrorData.Context.Should().BeSameAs(savepointErrDb);
            await txInterceptor.TransactionFailedAsync(
                outerTx.GetDbTransaction(),
                realErrorData,
                CancellationToken.None
            );

            Volatile.Read(ref disposed).Should().Be(0);
            await outerTx.CommitAsync();
            Volatile.Read(ref disposed).Should().Be(1);
        }

        // 3. IdempotencyBehavior still releases claim when handler throws or fails AFTER registering a failing deferred lease
        await using (
            var idemDb = new SqlServerIdentityDbContext(
                schemaOpts,
                new DatabaseOptions { Provider = "Sqlite" },
                caller
            )
        )
        {
            var services = new ServiceCollection();
            services.AddSingleton(idemDb);
            services.AddSingleton<IdentityDbContext>(idemDb);
            services.AddModuleReceiptContext<SqlServerIdentityDbContext>("Identity");
            services.AddScoped<IModuleDbContextResolver, ModuleDbContextResolver>();
            services.AddSingleton(caller);
            services.AddSingleton<IRlsElevationScope>(new RlsElevationScope());
            services.AddSingleton<IIdempotencyContext>(new IdempotencyContext());
            services.AddSingleton<IHttpContextAccessor>(new HttpContextAccessor());
            services.AddSingleton<ICacheService>(new ConfigurableTestCacheService());
            services.AddLogging();
            await using var sp = services.BuildServiceProvider();

            var behavior = new IdempotencyBehavior<SaveDashboardPresetCommand, Result<string>>(
                sp,
                NullLogger<IdempotencyBehavior<SaveDashboardPresetCommand, Result<string>>>.Instance
            );

            var failingLeaseOnThrow = Substitute.For<IAsyncDisposable>();
            failingLeaseOnThrow
                .When(l => l.DisposeAsync())
                .Throw(new InvalidOperationException("Simulated lease release error on rollback."));
            var throwCmd = new SaveDashboardPresetCommand("Throw After Lease")
            {
                IdempotencyKey = "throw-lease-release-key",
            };
            var throwAct = async () =>
                await behavior.Handle(
                    throwCmd,
                    () =>
                    {
                        TransactionCompletionRegistry
                            .TryDeferDisposal(idemDb, failingLeaseOnThrow)
                            .Should()
                            .BeTrue();
                        throw new ApplicationException("Original handler failure.");
                    },
                    CancellationToken.None
                );
            await throwAct.Should().ThrowAsync<ApplicationException>();
            (
                await idemDb
                    .Set<ModuleIdempotencyReceipt>()
                    .AsNoTracking()
                    .AnyAsync(r => r.Operation == nameof(SaveDashboardPresetCommand))
            )
                .Should()
                .BeFalse(
                    "claim must be released even if deferred lease disposal throws during rollback"
                );

            var failingLeaseOnFailureResult = Substitute.For<IAsyncDisposable>();
            failingLeaseOnFailureResult
                .When(l => l.DisposeAsync())
                .Throw(
                    new InvalidOperationException(
                        "Simulated lease release error on Result.Failure."
                    )
                );
            var failCmd = new SaveDashboardPresetCommand("Fail After Lease")
            {
                IdempotencyKey = "fail-lease-release-key",
            };
            var failRes = await behavior.Handle(
                failCmd,
                () =>
                {
                    TransactionCompletionRegistry
                        .TryDeferDisposal(idemDb, failingLeaseOnFailureResult)
                        .Should()
                        .BeTrue();
                    return Task.FromResult(Result.Failure<string>(Error.Validation("V", "fail")));
                },
                CancellationToken.None
            );
            failRes.IsFailure.Should().BeTrue();
            (
                await idemDb
                    .Set<ModuleIdempotencyReceipt>()
                    .AsNoTracking()
                    .AnyAsync(r => r.Operation == nameof(SaveDashboardPresetCommand))
            )
                .Should()
                .BeFalse("claim must also be released cleanly after Result.Failure rollback");
        }

        // 4. Directly disposing an uncommitted transaction prevents stale callbacks on next tx;
        //    throwing ILogger in diagnostics never escapes CompleteCommittedAsync or skips disposals.
        var staleCallbackCount = 0;
        var secondCallbackCount = 0;
        var staleLeaseDisposed = 0;
        var secondLeaseDisposed = 0;
        var throwingLogger = new ThrowingTestLogger();

        var guardedOpts = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .AddInterceptors(auditInterceptor, txInterceptor)
            .Options;
        await using (
            var staleDb = new SqlServerIdentityDbContext(
                guardedOpts,
                new DatabaseOptions { Provider = "Sqlite" },
                caller
            )
        )
        {
            var tx1 = await staleDb.Database.BeginTransactionAsync();
            TransactionCompletionRegistry
                .TryRegisterPostCommitAction(staleDb, _ =>
                {
                    Interlocked.Increment(ref staleCallbackCount);
                    return Task.CompletedTask;
                })
                .Should()
                .BeTrue();
            TransactionCompletionRegistry
                .TryDeferDisposal(
                    staleDb,
                    new CallbackAsyncDisposable(() =>
                    {
                        Interlocked.Increment(ref staleLeaseDisposed);
                        return ValueTask.CompletedTask;
                    })
                )
                .Should()
                .BeTrue();

            // Dispose without RollbackAsync (EF TransactionRolledBack is skipped on raw DisposeAsync)
            await tx1.DisposeAsync();

            await using var tx2 = await staleDb.Database.BeginTransactionAsync();
            Volatile.Read(ref staleLeaseDisposed).Should().Be(1);
            TransactionCompletionRegistry
                .TryRegisterPostCommitAction(staleDb, _ =>
                {
                    Interlocked.Increment(ref secondCallbackCount);
                    return Task.CompletedTask;
                })
                .Should()
                .BeTrue();
            TransactionCompletionRegistry
                .TryDeferDisposal(
                    staleDb,
                    new CallbackAsyncDisposable(() =>
                    {
                        Interlocked.Increment(ref secondLeaseDisposed);
                        return ValueTask.CompletedTask;
                    })
                )
                .Should()
                .BeTrue();
            await tx2.CommitAsync();
        }

        Volatile.Read(ref staleCallbackCount).Should().Be(0);
        Volatile.Read(ref secondCallbackCount).Should().Be(1);
        Volatile.Read(ref secondLeaseDisposed).Should().Be(1);

        await using (
            var logDb = new SqlServerIdentityDbContext(
                schemaOpts,
                new DatabaseOptions { Provider = "Sqlite" },
                caller
            )
        )
        {
            await using var uow = new IdentityUnitOfWork(logDb);
            await uow.BeginTransactionAsync();
            var tailDisposed = 0;
            TransactionCompletionRegistry
                .TryRegisterPostCommitAction(logDb, _ =>
                    throw new InvalidOperationException("Action throws while logger also throws.")
                )
                .Should()
                .BeTrue();
            TransactionCompletionRegistry
                .TryDeferDisposal(
                    logDb,
                    new CallbackAsyncDisposable(() =>
                        ValueTask.FromException(new InvalidOperationException("Lease 1 throws."))
                    )
                )
                .Should()
                .BeTrue();
            TransactionCompletionRegistry
                .TryDeferDisposal(
                    logDb,
                    new CallbackAsyncDisposable(() =>
                    {
                        Interlocked.Increment(ref tailDisposed);
                        return ValueTask.CompletedTask;
                    })
                )
                .Should()
                .BeTrue();

            var committedTx = logDb.Database.CurrentTransaction!;
            await committedTx.CommitAsync();
            var completeAct = () =>
                TransactionCompletionRegistry.CompleteCommittedAsync(
                    logDb,
                    CancellationToken.None,
                    throwingLogger,
                    committedTx.TransactionId
                );
            await completeAct.Should().NotThrowAsync();
            throwingLogger.LogAttempts.Should().BeGreaterThan(0);
            Volatile.Read(ref tailDisposed).Should().Be(1);

            // R6-01: Stale rollback/commit completion targeting an earlier txId must never drain or
            // dispose active callbacks/leases registered on a newer transaction.
            await using var guardedActiveDb = new SqlServerIdentityDbContext(
                guardedOpts,
                new DatabaseOptions { Provider = "Sqlite" },
                caller
            );
            await using var priorTx = await guardedActiveDb.Database.BeginTransactionAsync();
            var priorTxId = priorTx.TransactionId;
            await priorTx.CommitAsync();
            await priorTx.DisposeAsync();

            await using var activeTx = await guardedActiveDb.Database.BeginTransactionAsync();
            var activeActionRan = 0;
            var activeLeaseDisposed = 0;
            TransactionCompletionRegistry
                .TryRegisterPostCommitAction(guardedActiveDb, _ =>
                {
                    Interlocked.Increment(ref activeActionRan);
                    return Task.CompletedTask;
                })
                .Should()
                .BeTrue();
            TransactionCompletionRegistry
                .TryDeferDisposal(
                    guardedActiveDb,
                    new CallbackAsyncDisposable(() =>
                    {
                        Interlocked.Increment(ref activeLeaseDisposed);
                        return ValueTask.CompletedTask;
                    })
                )
                .Should()
                .BeTrue();

            await TransactionCompletionRegistry.CompleteRolledBackAsync(
                guardedActiveDb,
                transactionId: priorTxId
            );
            await TransactionCompletionRegistry.CompleteCommittedAsync(
                guardedActiveDb,
                CancellationToken.None,
                transactionId: priorTxId
            );
            Volatile.Read(ref activeLeaseDisposed).Should().Be(0);
            Volatile.Read(ref activeActionRan).Should().Be(0);

            await activeTx.CommitAsync();
            Volatile.Read(ref activeActionRan).Should().Be(1);
            Volatile.Read(ref activeLeaseDisposed).Should().Be(1);
        }
    }

    private sealed class ThrowingTestLogger : ILogger
    {
        public int LogAttempts { get; private set; }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        )
        {
            LogAttempts++;
            throw new InvalidOperationException("Logger sink offline.");
        }
    }

    private sealed class CallbackAsyncDisposable(Func<ValueTask> onDispose) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => onDispose();
    }

    private sealed class FailOnceRollbackTransactionInterceptor : DbTransactionInterceptor
    {
        public bool FailNextRollback { get; set; }

        public override ValueTask<InterceptionResult> TransactionRollingBackAsync(
            DbTransaction transaction,
            TransactionEventData eventData,
            InterceptionResult result,
            CancellationToken cancellationToken = default
        )
        {
            if (FailNextRollback)
            {
                FailNextRollback = false;
                throw new InvalidOperationException("Simulated pre-provider rollback failure.");
            }

            return base.TransactionRollingBackAsync(
                transaction,
                eventData,
                result,
                cancellationToken
            );
        }
    }

    [Fact]
    public async Task AuditArchivalJob_PreservesSecurityPolicyRolloutMarkers_AcrossArchiveAndPurge()
    {
        await using var harness = await CreateHarnessAsync();
        var permSettingsUpdate = CreatePermission("tenant_settings", "update");
        var permPolicyUpdate = CreatePermission("tenant_security_policy", "update");

        var revokedTenantId = Guid.NewGuid();
        var emptiedTenantId = Guid.NewGuid();
        var revokedRoleId = Guid.NewGuid();
        var emptiedRoleId = Guid.NewGuid();

        harness.SeedContext.Permissions.AddRange(permSettingsUpdate, permPolicyUpdate);
        harness.SeedContext.Tenants.AddRange(
            new Tenant
            {
                Id = revokedTenantId,
                Name = "Revoked Policy Tenant",
                Code = "REV1",
                IsActive = true,
                EditionName = "sports-enterprise",
                Kind = TenantKind.Customer,
                Settings = new TenantSettings { TenantId = revokedTenantId },
            },
            new Tenant
            {
                Id = emptiedTenantId,
                Name = "Emptied Pool Tenant",
                Code = "EMP1",
                IsActive = true,
                EditionName = "sports-enterprise",
                Kind = TenantKind.Customer,
                Settings = new TenantSettings { TenantId = emptiedTenantId },
            }
        );
        harness.SeedContext.Roles.AddRange(
            new Identity.Domain.Entities.Role
            {
                Id = revokedRoleId,
                TenantId = revokedTenantId,
                Code = "TENANT_SUPER_ADMIN",
                NameEn = "Super",
                NameAr = "مدير",
                IsTenantSuperAdmin = true,
                IsActive = true,
            },
            new Identity.Domain.Entities.Role
            {
                Id = emptiedRoleId,
                TenantId = emptiedTenantId,
                Code = "TENANT_SUPER_ADMIN",
                NameEn = "Super",
                NameAr = "مدير",
                IsTenantSuperAdmin = true,
                IsActive = true,
            }
        );
        // revokedTenant holds tenant_settings.update only (operator explicitly revoked tenant_security_policy.update)
        harness.SeedContext.TenantPermissions.Add(
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = revokedTenantId,
                PermissionId = permSettingsUpdate.Id,
                AssignedBy = revokedRoleId,
                AssignedAt = DateTime.UtcNow,
            }
        );

        var agedTs = DateTime.UtcNow.AddDays(-900);
        harness.SeedContext.AuditLogs.AddRange(
            new AuditLog
            {
                Id = Guid.NewGuid(),
                EventType = RoleAndAdminSeeder.SecurityPolicyRolloutEventType,
                EntityType = nameof(TenantPermission),
                EntityId = revokedTenantId.ToString("N"),
                TenantId = revokedTenantId,
                IsSuccess = true,
                ModuleTag = "Identity",
                Timestamp = agedTs,
                Metadata = "Commercial tenant_security_policy.update rollout reconciled.",
            },
            new AuditLog
            {
                Id = Guid.NewGuid(),
                EventType = RoleAndAdminSeeder.SecurityPolicyRolloutEventType,
                EntityType = nameof(TenantPermission),
                EntityId = emptiedTenantId.ToString("N"),
                TenantId = emptiedTenantId,
                IsSuccess = true,
                ModuleTag = "Identity",
                Timestamp = agedTs,
                Metadata = "Commercial tenant_security_policy.update rollout reconciled.",
            },
            new AuditLog
            {
                Id = Guid.NewGuid(),
                EventType = AuditEventTypes.Request,
                EntityType = "Tenant",
                EntityId = revokedTenantId.ToString("N"),
                TenantId = revokedTenantId,
                IsSuccess = true,
                ModuleTag = "Identity",
                Timestamp = agedTs,
            },
            new AuditLog
            {
                Id = Guid.NewGuid(),
                EventType = AuditEventTypes.PermissionGranted,
                EntityType = nameof(Role),
                EntityId = revokedRoleId.ToString("N"),
                TenantId = revokedTenantId,
                IsSuccess = true,
                ModuleTag = "Identity",
                Timestamp = DateTime.UtcNow.AddDays(-120),
                Metadata = """{"roleId":"role-123","changedPermissions":3}""",
            }
        );
        await harness.SeedContext.SaveChangesAsync();

        var auditRepo = new AuditLogRepository(harness.SeedContext);
        var cfg = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Audit:ArchiveAfterDays"] = "90",
                    ["Audit:PurgeAfterDays"] = "730",
                    ["SeedDatabase:SuperAdminInitialPassword"] = "BootstrapPass!2026#",
                }
            )
            .Build();
        var archivalJob = new AuditArchivalJob(
            auditRepo,
            cfg,
            NullLogger<AuditArchivalJob>.Instance
        );
        // Execute nightly archival/purge: regular aged record (>730d) is tagged cold-tier and purged,
        // while permanent SecurityPolicyRollout markers remain exempted across archival and purge.
        await archivalJob.ExecuteAsync(CancellationToken.None);

        (
            await harness
                .SeedContext.AuditLogs.IgnoreQueryFilters()
                .AnyAsync(a => a.EventType == AuditEventTypes.Request)
        )
            .Should()
            .BeFalse();
        var survivingMarkers = await harness
            .SeedContext.AuditLogs.IgnoreQueryFilters()
            .AsNoTracking()
            .CountAsync(a => a.EventType == RoleAndAdminSeeder.SecurityPolicyRolloutEventType);
        survivingMarkers.Should().Be(2);

        // Tenant hot-archived record keeps its original Metadata properties alongside archival tags
        var archivedPermissionAudit = await harness
            .SeedContext.AuditLogs.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(a => a.EventType == AuditEventTypes.PermissionGranted);
        archivedPermissionAudit.Metadata.Should().Contain("\"roleId\":\"role-123\"");
        archivedPermissionAudit.Metadata.Should().Contain("\"changedPermissions\":3");
        archivedPermissionAudit.Metadata.Should().Contain("\"archivalTier\":2");

        // Re-synchronizing roles MUST still respect both the revoked policy grant AND the emptied pool,
        // and MUST NOT treat an inactive (IsActive = false) tenant_settings.update pool row as active.
        var inactiveTenantId = Guid.NewGuid();
        var inactiveRoleId = Guid.NewGuid();
        harness.SeedContext.Tenants.Add(
            new Tenant
            {
                Id = inactiveTenantId,
                Name = "Inactive Pool Tenant",
                Code = "INA1",
                IsActive = true,
                EditionName = "sports-enterprise",
                Kind = TenantKind.Customer,
                Settings = new TenantSettings { TenantId = inactiveTenantId },
            }
        );
        harness.SeedContext.Roles.Add(
            new Identity.Domain.Entities.Role
            {
                Id = inactiveRoleId,
                TenantId = inactiveTenantId,
                Code = "TENANT_SUPER_ADMIN",
                NameEn = "Super",
                NameAr = "مدير",
                IsTenantSuperAdmin = true,
                IsActive = true,
            }
        );
        var deactivatedPolicyTenantId = Guid.NewGuid();
        var deactivatedPolicyRoleId = Guid.NewGuid();
        harness.SeedContext.Tenants.Add(
            new Tenant
            {
                Id = deactivatedPolicyTenantId,
                Name = "Deactivated Policy Pool Tenant",
                Code = "DPP1",
                IsActive = true,
                EditionName = "sports-enterprise",
                Kind = TenantKind.Customer,
                Settings = new TenantSettings { TenantId = deactivatedPolicyTenantId },
            }
        );
        harness.SeedContext.Roles.Add(
            new Identity.Domain.Entities.Role
            {
                Id = deactivatedPolicyRoleId,
                TenantId = deactivatedPolicyTenantId,
                Code = "TENANT_SUPER_ADMIN",
                NameEn = "Super",
                NameAr = "مدير",
                IsTenantSuperAdmin = true,
                IsActive = true,
            }
        );
        harness.SeedContext.TenantPermissions.AddRange(
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = inactiveTenantId,
                PermissionId = permSettingsUpdate.Id,
                AssignedBy = inactiveRoleId,
                AssignedAt = DateTime.UtcNow,
                IsActive = false,
            },
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = deactivatedPolicyTenantId,
                PermissionId = permSettingsUpdate.Id,
                AssignedBy = deactivatedPolicyRoleId,
                AssignedAt = DateTime.UtcNow,
                IsActive = true,
            },
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = deactivatedPolicyTenantId,
                PermissionId = permPolicyUpdate.Id,
                AssignedBy = deactivatedPolicyRoleId,
                AssignedAt = DateTime.UtcNow,
                IsActive = false,
            }
        );
        await harness.SeedContext.SaveChangesAsync();

        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Hash(Arg.Any<string>()).Returns(ci => $"H::{ci.Arg<string>()}");
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(Environments.Development);
        using (SeedingScope.Begin())
        {
            await RoleAndAdminSeeder.SyncAsync(
                harness.SeedContext,
                hasher,
                [permSettingsUpdate, permPolicyUpdate],
                NullLogger.Instance,
                CancellationToken.None,
                configuration: cfg,
                hostEnvironment: env
            );
        }

        var revokedFinalPerms = await harness
            .SeedContext.TenantPermissions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(tp => tp.TenantId == revokedTenantId && !tp.IsDeleted)
            .Select(tp => tp.PermissionId)
            .ToListAsync();
        revokedFinalPerms.Should().BeEquivalentTo([permSettingsUpdate.Id]);

        var emptiedFinalPerms = await harness
            .SeedContext.TenantPermissions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(tp => tp.TenantId == emptiedTenantId && !tp.IsDeleted)
            .ToListAsync();
        emptiedFinalPerms.Should().BeEmpty();

        var inactiveTenantPolicyCount = await harness
            .SeedContext.TenantPermissions.IgnoreQueryFilters()
            .AsNoTracking()
            .CountAsync(tp => tp.TenantId == inactiveTenantId && !tp.IsDeleted && tp.IsActive);
        inactiveTenantPolicyCount.Should().Be(0);

        // Own Catch (#738 #5): Inactive tenant_security_policy.update row (IsActive = false) with
        // active tenant_settings.update MUST NOT grant RolePermission for tenant_security_policy.update.
        var deactivatedRolePermIds = await harness
            .SeedContext.RolePermissions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(rp => rp.RoleId == deactivatedPolicyRoleId && !rp.IsDeleted)
            .Select(rp => rp.PermissionId)
            .ToListAsync();
        deactivatedRolePermIds.Should().BeEquivalentTo([permSettingsUpdate.Id]);
    }

    [Fact]
    public async Task RollbackRetry_UnicodeThemeBackfill_PresetLockIsolation_AndLegacyMenuRetirementCycle()
    {
        // 1. IdempotencyBehavior recovers when first RollbackAsync fails -> releases claim so identical key succeeds on retry
        await using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(adminId)
            .ForTenant(tenantId)
            .WithPermissions("tenant_settings.update", "menus.customize", "menus.customize_tenant");

        var failRollbackInterceptor = new FailOnceRollbackTransactionInterceptor
        {
            FailNextRollback = true,
        };
        var opts = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .AddInterceptors(failRollbackInterceptor)
            .Options;
        await using (
            var initDb = new SqlServerIdentityDbContext(
                opts,
                new DatabaseOptions { Provider = "Sqlite" },
                caller
            )
        )
        {
            await initDb.Database.EnsureCreatedAsync();
            initDb.Tenants.Add(
                new Tenant
                {
                    Id = tenantId,
                    Code = "RB2",
                    Name = "Retry Tenant",
                    IsActive = true,
                    Settings = new TenantSettings { TenantId = tenantId },
                }
            );
            await initDb.SaveChangesAsync();
        }

        await using (
            var retryDb = new SqlServerIdentityDbContext(
                opts,
                new DatabaseOptions { Provider = "Sqlite" },
                caller
            )
        )
        {
            var services = new ServiceCollection();
            services.AddSingleton(retryDb);
            services.AddSingleton<IdentityDbContext>(retryDb);
            services.AddModuleReceiptContext<SqlServerIdentityDbContext>("Identity");
            services.AddScoped<IModuleDbContextResolver, ModuleDbContextResolver>();
            services.AddSingleton(caller);
            services.AddSingleton<IRlsElevationScope>(new RlsElevationScope());
            services.AddSingleton<IIdempotencyContext>(new IdempotencyContext());
            services.AddSingleton<IHttpContextAccessor>(new HttpContextAccessor());
            services.AddSingleton<ICacheService>(new ConfigurableTestCacheService());
            services.AddLogging();
            await using var sp = services.BuildServiceProvider();

            var behavior = new IdempotencyBehavior<SaveDashboardPresetCommand, Result<string>>(
                sp,
                NullLogger<IdempotencyBehavior<SaveDashboardPresetCommand, Result<string>>>.Instance
            );
            var cmd = new SaveDashboardPresetCommand("Retry Key")
            {
                IdempotencyKey = "rollback-retry-key",
            };

            var firstAct = () =>
                behavior.Handle(
                    cmd,
                    () =>
                        Task.FromResult(
                            Result.Failure<string>(Error.Validation("FAIL", "Forced failure"))
                        ),
                    CancellationToken.None
                );
            await firstAct
                .Should()
                .ThrowAsync<InvalidOperationException>()
                .WithMessage("*Simulated pre-provider rollback failure*");

            var retryRes = await behavior.Handle(
                cmd,
                () => Task.FromResult(Result.Success("preset-ok")),
                CancellationToken.None
            );
            retryRes.IsSuccess.Should().BeTrue();
            retryRes.Value.Should().Be("preset-ok");
        }

        // 2. IdentityTenantBackfillSeeder preserves 4,000-char Arabic LoginTheme without escaping past 20,000 limit
        var arabicHeadline = new string('ع', 4000);
        await using (
            var themeDb = new SqlServerIdentityDbContext(
                opts,
                new DatabaseOptions { Provider = "Sqlite" },
                FakeCurrentUser.SystemProtectedAdmin().WithId(adminId)
            )
        )
        {
            themeDb.LoginThemes.Add(
                new LoginTheme
                {
                    Id = Guid.NewGuid(),
                    Name = "Arabic Unicode BuiltIn",
                    Slug = "arabic-unicode-builtin",
                    IsSystem = true,
                    IsActive = true,
                    ThemeDataJson = $$$"""{"headline":"{{{arabicHeadline}}}","customCss":""}""",
                }
            );
            await themeDb.SaveChangesAsync();

            using (SeedingScope.Begin())
            {
                await IdentityTenantBackfillSeeder.EnsureAsync(themeDb, NullLogger.Instance);
            }

            var savedTheme = await themeDb
                .LoginThemes.AsNoTracking()
                .SingleAsync(t => t.Slug == "arabic-unicode-builtin");
            savedTheme.ThemeDataJson.Should().NotContain("customCss");
            savedTheme.ThemeDataJson.Should().Contain(arabicHeadline);
            savedTheme.ThemeDataJson.Length.Should().BeLessThan(5000);
        }

        // 3. SaveDashboardPreset acquires tenant DB lock in active tx and ignores Redis unlock failure post-save
        var throwingLease = Substitute.For<IAsyncDisposable>();
        throwingLease
            .When(l => l.DisposeAsync())
            .Throw(new InvalidOperationException("Simulated Redis release disconnect."));
        var throwingLock = Substitute.For<IDistributedLock>();
        throwingLock
            .AcquireAsync(
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(throwingLease);
        var spyTenantRepo = Substitute.For<ITenantRepository>();
        spyTenantRepo
            .GetByIdAsync(tenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = tenantId,
                    Code = "RB2",
                    Name = "Preset",
                    Settings = new TenantSettings
                    {
                        TenantId = tenantId,
                        DashboardThemeJson = """{"colorTheme":"blue"}""",
                    },
                }
            );
        var noTxUow = Substitute.For<IIdentityUnitOfWork>();
        noTxUow.HasActiveTransaction.Returns(false);
        noTxUow
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result>>>()(ci.Arg<CancellationToken>())
            );
        var customRepo = Substitute.For<ICustomizationRepository>();
        var presetWithoutTxRes = await new SaveDashboardPresetCommandHandler(
            customRepo,
            spyTenantRepo,
            CreatePassthroughEncryption(),
            noTxUow,
            FakeCurrentUser
                .Authenticated()
                .WithId(adminId)
                .ForTenant(tenantId)
                .WithPermissions("tenant_settings.update"),
            CreateLocalizer(),
            distributedLock: throwingLock
        ).Handle(new SaveDashboardPresetCommand("Resilient Preset"), CancellationToken.None);
        presetWithoutTxRes.IsSuccess.Should().BeTrue();
        await spyTenantRepo
            .Received(1)
            .LockTenantForQuotaAsync(tenantId, Arg.Any<CancellationToken>());
        spyTenantRepo.ClearReceivedCalls();

        var activeTxUow = Substitute.For<IIdentityUnitOfWork>();
        activeTxUow.HasActiveTransaction.Returns(true);
        activeTxUow.TryDeferDisposalUntilTransactionEnd(Arg.Any<IAsyncDisposable>()).Returns(true);
        var presetWithTxRes = await new SaveDashboardPresetCommandHandler(
            customRepo,
            spyTenantRepo,
            CreatePassthroughEncryption(),
            activeTxUow,
            FakeCurrentUser
                .Authenticated()
                .WithId(adminId)
                .ForTenant(tenantId)
                .WithPermissions("tenant_settings.update"),
            CreateLocalizer(),
            distributedLock: throwingLock
        ).Handle(new SaveDashboardPresetCommand("Locked Preset"), CancellationToken.None);
        presetWithTxRes.IsSuccess.Should().BeTrue();
        await spyTenantRepo
            .Received(1)
            .LockTenantForQuotaAsync(tenantId, Arg.Any<CancellationToken>());

        // 4. SaveMenuOverride acquires tenant row lock in transaction and rejects retiring a legacy override that exposes a cycle
        await using (
            var menuDb = new SqlServerIdentityDbContext(
                opts,
                new DatabaseOptions { Provider = "Sqlite" },
                FakeCurrentUser.SystemProtectedAdmin().WithId(adminId)
            )
        )
        {
            var wsId = Guid.NewGuid();
            menuDb.Workspaces.Add(
                new Workspace
                {
                    Id = wsId,
                    Key = "admin",
                    NameEn = "Admin",
                    NameAr = "إدارة",
                    IsActive = true,
                }
            );
            var itemA = new MenuItem
            {
                Id = Guid.NewGuid(),
                WorkspaceId = wsId,
                Slug = "menu-a",
                NameEn = "Menu A",
                NameAr = "أ",
                Order = 1,
                ParentMenuItemId = null,
            };
            var itemB = new MenuItem
            {
                Id = Guid.NewGuid(),
                WorkspaceId = wsId,
                Slug = "menu-b",
                NameEn = "Menu B",
                NameAr = "ب",
                Order = 2,
                ParentMenuItemId = null,
            };
            // Base: A -> B, B -> root; Legacy personal overrides: A -> root, B -> A (retiring legacy A exposes A -> B -> A)
            itemA.ParentMenuItemId = itemB.Id;
            menuDb.MenuItems.AddRange(itemA, itemB);
            var legacyOverrideA = new TenantMenuOverride
            {
                Id = Guid.NewGuid(),
                MenuItemId = itemA.Id,
                TenantId = null,
                AdminId = adminId,
                Scope = MenuOverrideScope.User,
                ParentMenuItemIdOverride = Guid.Empty,
                CreatedAt = DateTime.UtcNow,
            };
            var legacyOverrideB = new TenantMenuOverride
            {
                Id = Guid.NewGuid(),
                MenuItemId = itemB.Id,
                TenantId = null,
                AdminId = adminId,
                Scope = MenuOverrideScope.User,
                ParentMenuItemIdOverride = itemA.Id,
                CreatedAt = DateTime.UtcNow,
            };
            menuDb.TenantMenuOverrides.AddRange(legacyOverrideA, legacyOverrideB);
            await menuDb.SaveChangesAsync();

            var menuSaveHandler = new SaveMenuOverrideCommandHandler(
                new TenantMenuOverrideRepository(menuDb),
                new MenuItemRepository(menuDb),
                caller,
                new IdentityUnitOfWork(menuDb),
                CreateLocalizer(),
                rlsElevation: new RlsElevationScope(),
                tenantRepository: new TenantRepository(menuDb)
            );
            var cycleOnRetireRes = await menuSaveHandler.Handle(
                new SaveMenuOverrideCommand(
                    itemA.Id,
                    MenuOverrideScope.User,
                    NameEnOverride: null,
                    NameArOverride: null,
                    OrderOverride: null,
                    ParentMenuItemIdOverride: Guid.Empty,
                    IsHidden: false
                ),
                CancellationToken.None
            );
            cycleOnRetireRes.IsFailure.Should().BeTrue();
            cycleOnRetireRes.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
            (
                await menuDb
                    .TenantMenuOverrides.IgnoreQueryFilters()
                    .AsNoTracking()
                    .AnyAsync(o => o.Id == legacyOverrideA.Id && !o.IsDeleted)
            )
                .Should()
                .BeTrue("legacy override must NOT be deleted when retirement exposes a cycle");

            // Valid non-cyclic override persists cleanly through ExecuteInTransactionAsync + LockTenantForQuotaAsync
            var validSaveRes = await menuSaveHandler.Handle(
                new SaveMenuOverrideCommand(
                    itemA.Id,
                    MenuOverrideScope.Tenant,
                    NameEnOverride: "Tenant A",
                    NameArOverride: null,
                    OrderOverride: 5,
                    ParentMenuItemIdOverride: Guid.Empty,
                    IsHidden: false
                ),
                CancellationToken.None
            );
            validSaveRes
                .IsSuccess.Should()
                .BeTrue(
                    validSaveRes.IsFailure
                        ? $"{validSaveRes.Error.Code}: {validSaveRes.Error.Message}"
                        : string.Empty
                );
        }
    }

    [Fact]
    public async Task SecurityPolicyInheritance_Concurrency_ColorNormalization_AndMenuHierarchyLocks_EnforceAllInvariants()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"scripe-r6-reg-{Guid.NewGuid():N}.db");
        var connStr = $"Data Source={dbPath};Cache=Shared";
        var opts = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(connStr)
            .Options;
        var rootId = Guid.NewGuid();
        var childId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var rootRv = Guid.NewGuid().ToByteArray();
        var childRv = Guid.NewGuid().ToByteArray();

        try
        {
            await using (
                var seedDb = new SqlServerIdentityDbContext(
                    opts,
                    new DatabaseOptions { Provider = "Sqlite" },
                    FakeCurrentUser.SystemProtectedAdmin().WithId(adminId)
                )
            )
            {
                await seedDb.Database.EnsureCreatedAsync();

                var root = new Tenant
                {
                    Id = rootId,
                    Name = "Root Org",
                    Code = "ROOT",
                    IsActive = true,
                    Settings = new TenantSettings
                    {
                        TenantId = rootId,
                        IsSafeMode = true,
                        TermsOfServiceUrl = "https://root.example/tos",
                        PrivacyPolicyUrl = "https://root.example/privacy",
                        PrimaryColor = "primary",
                        SecondaryColor = "secondary",
                        AuthenticationMode = TenantAuthenticationMode.SsoOnly,
                        DashboardThemeJson = """{"colorTheme":"blue"}""",
                    },
                };
                typeof(Tenant).GetProperty(nameof(Tenant.RowVersion))!.SetValue(root, rootRv);
                var child = new Tenant
                {
                    Id = childId,
                    Name = "Child Org",
                    Code = "CHILD",
                    ParentTenantId = rootId,
                    IsActive = true,
                };
                typeof(Tenant).GetProperty(nameof(Tenant.RowVersion))!.SetValue(child, childRv);
                seedDb.Tenants.AddRange(root, child);
                await seedDb.SaveChangesAsync();
                childRv = child.RowVersion!;
            }

            var childAdmin = FakeCurrentUser
                .Authenticated()
                .WithId(adminId)
                .ForTenant(childId)
                .WithPermissions(
                    "tenant_security_policy.update",
                    "tenant_settings.view",
                    "tenant_settings.update",
                    "tenants.view",
                    "menus.customize",
                    "menus.customize_tenant"
                );
            var idEnc = CreatePassthroughEncryption();
            var idpRepo = Substitute.For<IIdentityProviderRepository>();
            idpRepo
                .GetEnabledForAdminsAsync(
                    Arg.Any<Guid>(),
                    Arg.Any<string>(),
                    Arg.Any<CancellationToken>()
                )
                .Returns([]);
            idpRepo
                .GetEnabledForCustomerAccountsAsync(
                    Arg.Any<Guid>(),
                    Arg.Any<string>(),
                    Arg.Any<CancellationToken>()
                )
                .Returns([]);

            // R6-08 + R6-10 + R6-13: Child inheriting SafeMode + legal links + SsoOnly preserves
            // IsSafeMode=true and Terms/Privacy URLs across first local policy write, and permits
            // PasswordExpiryDays-only patch even with 0 active SSO providers.
            await using (
                var childDb = new SqlServerIdentityDbContext(
                    opts,
                    new DatabaseOptions { Provider = "Sqlite" },
                    childAdmin
                )
            )
            {
                var res = await new UpdateCurrentTenantSecurityPolicyCommandHandler(
                    new TenantRepository(childDb),
                    childAdmin,
                    new IdentityUnitOfWork(childDb),
                    CreateLocalizer(),
                    identityProviderRepository: idpRepo,
                    rlsElevation: new RlsElevationScope()
                ).Handle(
                    new UpdateCurrentTenantSecurityPolicyCommand(
                        PasswordExpiryDays: 90,
                        RowVersion: childRv
                    ),
                    CancellationToken.None
                );
                res.IsSuccess.Should().BeTrue();
            }

            await using (
                var verifyDb = new SqlServerIdentityDbContext(
                    opts,
                    new DatabaseOptions { Provider = "Sqlite" },
                    childAdmin
                )
            )
            {
                var childRow = await verifyDb
                    .Tenants.Include(t => t.Settings)
                    .AsNoTracking()
                    .SingleAsync(t => t.Id == childId);
                childRow.Settings.Should().NotBeNull();
                childRow.Settings!.IsSafeMode.Should().BeTrue();
                childRow.Settings.TermsOfServiceUrl.Should().Be("https://root.example/tos");
                childRow.Settings.PrivacyPolicyUrl.Should().Be("https://root.example/privacy");
                childRow.Settings.PasswordExpiryDays.Should().Be(90);

                // Changing IdentityProviderMode to "custom" under stored SsoOnly MUST still check providers
                var switchCustomRes = await new UpdateCurrentTenantSecurityPolicyCommandHandler(
                    new TenantRepository(verifyDb),
                    childAdmin,
                    new IdentityUnitOfWork(verifyDb),
                    CreateLocalizer(),
                    identityProviderRepository: idpRepo,
                    rlsElevation: new RlsElevationScope()
                ).Handle(
                    new UpdateCurrentTenantSecurityPolicyCommand(
                        IdentityProviderMode: "custom",
                        RowVersion: childRow.Settings.RowVersion
                    ),
                    CancellationToken.None
                );
                switchCustomRes.IsFailure.Should().BeTrue();
                switchCustomRes.Error.Code.Should().Be(ErrorCodes.ValidationFailed);

                // R6-09: Existing TenantSettings with RowVersion = null + populated Tenant.RowVersion
                // must return null RowVersion on GET and 409 Conflict when submitting Tenant.RowVersion.
                await verifyDb
                    .TenantSettings.IgnoreQueryFilters()
                    .Where(s => s.TenantId == childId)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.RowVersion, (byte[]?)null));
                verifyDb.ChangeTracker.Clear();

                var customRepo = new CustomizationRepository(verifyDb);
                var secPolicy = new Identity.Infrastructure.Services.SecurityPolicyService(
                    new TenantRepository(verifyDb),
                    Substitute.For<IFeatureChecker>(),
                    Microsoft.Extensions.Options.Options.Create(
                        new Identity.Application.Options.SecurityOptions()
                    ),
                    Microsoft.Extensions.Options.Options.Create(
                        new Identity.Infrastructure.Services.JwtOptions()
                    ),
                    Microsoft.Extensions.Options.Options.Create(
                        new Identity.Infrastructure.Settings.VerificationSettings()
                    ),
                    Substitute.For<Microsoft.Extensions.Logging.ILogger<Identity.Infrastructure.Services.SecurityPolicyService>>()
                );
                var currentGet = await new GetCurrentTenantSettingsQueryHandler(
                    new TenantRepository(verifyDb),
                    customRepo,
                    secPolicy,
                    childAdmin,
                    CreateLocalizer()
                ).Handle(new GetCurrentTenantSettingsQuery(), CancellationToken.None);
                currentGet.IsSuccess.Should().BeTrue();
                currentGet.Value!.RowVersion.Should().BeNull();
                currentGet.Value.PrimaryColor.Should().Be("#3B82F6");
                currentGet.Value.SecondaryColor.Should().Be("#0F172A");

                var tenantGet = await new GetTenantSettingsQueryHandler(
                    new TenantRepository(verifyDb),
                    secPolicy,
                    idEnc,
                    new DataScopeService(
                        FakeCurrentUser
                            .SystemProtectedAdmin()
                            .WithId(adminId)
                            .WithPermissions("tenants.view")
                    ),
                    FakeCurrentUser
                        .SystemProtectedAdmin()
                        .WithId(adminId)
                        .WithPermissions("tenants.view"),
                    CreateLocalizer(),
                    new RlsElevationScope()
                ).Handle(
                    new GetTenantSettingsQuery(idEnc.Encrypt(childId)),
                    CancellationToken.None
                );
                tenantGet.IsSuccess.Should().BeTrue();
                tenantGet.Value!.RowVersion.Should().BeNull();
                tenantGet.Value.PrimaryColor.Should().Be("#3B82F6");
                tenantGet.Value.SecondaryColor.Should().Be("#0F172A");

                // R6-12: Re-submitting normalized GET colors alongside CompanyName change passes strict validator
                new UpdateCurrentTenantSettingsCommandValidator()
                    .Validate(
                        new UpdateCurrentTenantSettingsCommand(
                            CompanyName: "Child Updated",
                            PrimaryColor: currentGet.Value.PrimaryColor,
                            SecondaryColor: currentGet.Value.SecondaryColor
                        )
                    )
                    .IsValid.Should()
                    .BeTrue();
                new UpdateTenantSettingsCommandValidator()
                    .Validate(
                        new UpdateTenantSettingsCommand(
                            idEnc.Encrypt(childId),
                            CompanyName: "Child Updated",
                            PrimaryColor: tenantGet.Value.PrimaryColor,
                            SecondaryColor: tenantGet.Value.SecondaryColor
                        )
                    )
                    .IsValid.Should()
                    .BeTrue();

                // R6-09 negative proof: submitting parent Tenant.RowVersion when settings exist with null RowVersion => 409
                var staleTokenRes = await new UpdateCurrentTenantSecurityPolicyCommandHandler(
                    new TenantRepository(verifyDb),
                    childAdmin,
                    new IdentityUnitOfWork(verifyDb),
                    CreateLocalizer(),
                    rlsElevation: new RlsElevationScope()
                ).Handle(
                    new UpdateCurrentTenantSecurityPolicyCommand(
                        PasswordMinLength: 14,
                        RowVersion: childRv
                    ),
                    CancellationToken.None
                );
                staleTokenRes.IsFailure.Should().BeTrue();
                staleTokenRes.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
            }

            // R6-11: Concurrent first settings insert hitting duplicate TenantId unique constraint maps cleanly to 409
            var raceTenantId = Guid.NewGuid();
            var raceTenantRv = Guid.NewGuid().ToByteArray();
            var raceTenant = new Tenant
            {
                Id = raceTenantId,
                Name = "Race Tenant",
                Code = "RC2",
                IsActive = true,
            };
            typeof(Tenant)
                .GetProperty(nameof(Tenant.RowVersion))!
                .SetValue(raceTenant, raceTenantRv);
            var raceRepo = Substitute.For<ITenantRepository>();
            raceRepo
                .GetByIdWithSettingsAsync(raceTenantId, Arg.Any<CancellationToken>())
                .Returns(raceTenant);
            var raceUow = Substitute.For<IIdentityUnitOfWork>();
            raceUow
                .SaveChangesAsync(Arg.Any<CancellationToken>())
                .Returns<int>(_ =>
                    throw new DbUpdateException(
                        "Unique index violation",
                        new FakeUniqueConstraintInnerException(
                            "duplicate key value violates unique constraint \"IX_tenant_settings_tenant_id\"",
                            "23505",
                            "IX_tenant_settings_tenant_id"
                        )
                    )
                );
            var raceRes = await new UpdateCurrentTenantSecurityPolicyCommandHandler(
                raceRepo,
                FakeCurrentUser
                    .Authenticated()
                    .WithId(adminId)
                    .ForTenant(raceTenantId)
                    .WithPermissions("tenant_security_policy.update"),
                raceUow,
                CreateLocalizer()
            ).Handle(
                new UpdateCurrentTenantSecurityPolicyCommand(
                    PasswordMinLength: 12,
                    RowVersion: raceTenantRv
                ),
                CancellationToken.None
            );
            raceRes.IsFailure.Should().BeTrue();
            raceRes.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);

            // R6-03 + R6-04 + R6-05 + R6-07 + R6-15: Menu hierarchy locking, platform-user locking,
            // multi-legacy unscoped retirement, duplicate tenant override determinism, & unkeyed preset lock.
            var wsId = Guid.NewGuid();
            var mA = Guid.NewGuid();
            var mB = Guid.NewGuid();
            var mC = Guid.NewGuid();
            await using (
                var menuSeedDb = new SqlServerIdentityDbContext(
                    opts,
                    new DatabaseOptions { Provider = "Sqlite" },
                    FakeCurrentUser.SystemProtectedAdmin().WithId(adminId)
                )
            )
            {
                menuSeedDb.Workspaces.Add(
                    new Workspace
                    {
                        Id = wsId,
                        Key = "r6ws",
                        NameEn = "R6",
                        NameAr = "٦",
                        IsActive = true,
                    }
                );
                menuSeedDb.MenuItems.AddRange(
                    new MenuItem
                    {
                        Id = mA,
                        WorkspaceId = wsId,
                        Slug = "m-a",
                        NameEn = "MA",
                        NameAr = "أ",
                        Order = 1,
                    },
                    new MenuItem
                    {
                        Id = mB,
                        WorkspaceId = wsId,
                        Slug = "m-b",
                        NameEn = "MB",
                        NameAr = "ب",
                        Order = 2,
                    },
                    new MenuItem
                    {
                        Id = mC,
                        WorkspaceId = wsId,
                        Slug = "m-c",
                        NameEn = "MC",
                        NameAr = "ج",
                        Order = 3,
                    }
                );
                // Two duplicate legacy unscoped personal overrides + two duplicate tenant overrides
                var older = DateTime.UtcNow.AddMinutes(-10);
                var newer = DateTime.UtcNow.AddMinutes(-1);
                menuSeedDb.TenantMenuOverrides.AddRange(
                    new TenantMenuOverride
                    {
                        Id = Guid.NewGuid(),
                        MenuItemId = mA,
                        TenantId = null,
                        AdminId = adminId,
                        Scope = MenuOverrideScope.User,
                        NameEnOverride = "Legacy1",
                        CreatedAt = older,
                    },
                    new TenantMenuOverride
                    {
                        Id = Guid.NewGuid(),
                        MenuItemId = mA,
                        TenantId = null,
                        AdminId = adminId,
                        Scope = MenuOverrideScope.User,
                        NameEnOverride = "Legacy2",
                        CreatedAt = newer,
                    },
                    new TenantMenuOverride
                    {
                        Id = Guid.NewGuid(),
                        MenuItemId = mC,
                        TenantId = childId,
                        AdminId = null,
                        Scope = MenuOverrideScope.Tenant,
                        NameEnOverride = "OldTenantC",
                        ParentMenuItemIdOverride = mB,
                        CreatedAt = older,
                    },
                    new TenantMenuOverride
                    {
                        Id = Guid.NewGuid(),
                        MenuItemId = mC,
                        TenantId = childId,
                        AdminId = null,
                        Scope = MenuOverrideScope.Tenant,
                        NameEnOverride = "NewTenantC",
                        ParentMenuItemIdOverride = Guid.Empty,
                        CreatedAt = newer,
                    }
                );
                await menuSeedDb.SaveChangesAsync();
            }

            await using (
                var menuWorkDb = new SqlServerIdentityDbContext(
                    opts,
                    new DatabaseOptions { Provider = "Sqlite" },
                    childAdmin
                )
            )
            {
                var ovRepo = new TenantMenuOverrideRepository(menuWorkDb);
                var resolved = await ovRepo.GetResolvedOverridesAsync(adminId, childId);
                var effective = MenuOverrideResolutionHelper.ResolveEffectiveByMenuItem(resolved);
                effective[mC].NameEnOverride.Should().Be("NewTenantC");

                // SaveMenuOverride retires BOTH duplicate legacy unscoped rows and cleans duplicate tenant rows
                var saveHandler = new SaveMenuOverrideCommandHandler(
                    ovRepo,
                    new MenuItemRepository(menuWorkDb),
                    childAdmin,
                    new IdentityUnitOfWork(menuWorkDb),
                    CreateLocalizer(),
                    rlsElevation: new RlsElevationScope()
                );
                var retireBoth = await saveHandler.Handle(
                    new SaveMenuOverrideCommand(
                        mA,
                        MenuOverrideScope.User,
                        "ScopedA",
                        null,
                        1,
                        null,
                        false
                    ),
                    CancellationToken.None
                );
                retireBoth.IsSuccess.Should().BeTrue();
                (
                    await menuWorkDb
                        .TenantMenuOverrides.IgnoreQueryFilters()
                        .CountAsync(o =>
                            o.MenuItemId == mA
                            && o.TenantId == null
                            && o.AdminId == adminId
                            && !o.IsDeleted
                        )
                )
                    .Should()
                    .Be(0, "all duplicate legacy unscoped overrides must retire atomically");

                // Concurrent platform-user saves (tenantId=null) & delete serialization prevent A <-> B cycles
                var platAdmin = FakeCurrentUser
                    .SystemProtectedAdmin()
                    .WithId(adminId)
                    .WithPermissions("menus.customize", "menus.customize_tenant");
                await using (
                    var platWorkDb = new SqlServerIdentityDbContext(
                        opts,
                        new DatabaseOptions { Provider = "Sqlite" },
                        platAdmin
                    )
                )
                {
                    var platSave = new SaveMenuOverrideCommandHandler(
                        new TenantMenuOverrideRepository(platWorkDb),
                        new MenuItemRepository(platWorkDb),
                        platAdmin,
                        new IdentityUnitOfWork(platWorkDb),
                        CreateLocalizer(),
                        rlsElevation: new RlsElevationScope()
                    );
                    (
                        await platSave.Handle(
                            new SaveMenuOverrideCommand(
                                mB,
                                MenuOverrideScope.User,
                                null,
                                null,
                                null,
                                mC,
                                false
                            ),
                            CancellationToken.None
                        )
                    )
                        .IsSuccess.Should()
                        .BeTrue();
                    var platCycle = await platSave.Handle(
                        new SaveMenuOverrideCommand(
                            mC,
                            MenuOverrideScope.User,
                            null,
                            null,
                            null,
                            mB,
                            false
                        ),
                        CancellationToken.None
                    );
                    platCycle.IsFailure.Should().BeTrue();
                }

                // Save + Delete via DeleteMenuOverrideCommandHandler acquires hierarchy lock inside transaction
                var delId = await menuWorkDb
                    .TenantMenuOverrides.Where(o =>
                        o.TenantId == childId && o.MenuItemId == mA && !o.IsDeleted
                    )
                    .Select(o => o.Id)
                    .SingleAsync();
                var delRes = await new DeleteMenuOverrideCommandHandler(
                    ovRepo,
                    childAdmin,
                    new IdentityUnitOfWork(menuWorkDb),
                    CreateLocalizer(),
                    rlsElevation: new RlsElevationScope(),
                    menuItemRepository: new MenuItemRepository(menuWorkDb)
                ).Handle(new DeleteMenuOverrideCommand(delId), CancellationToken.None);
                delRes.IsSuccess.Should().BeTrue();

                // PostgreSQL & SQL Server transaction locks fail closed without active DB transaction (R6-06)
                await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    TenantRepository.AcquirePostgresAdvisoryXactLockAsync(
                        menuWorkDb,
                        "menu-hierarchy:test",
                        CancellationToken.None
                    )
                );
                await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    TenantRepository.AcquireSqlServerAppLockAsync(
                        menuWorkDb,
                        "menu-hierarchy:test",
                        CancellationToken.None
                    )
                );
            }

            // R6-03: Two concurrent unkeyed SaveDashboardPreset commands with MaxSaved=1 allow only 1 save
            var presetFc = Substitute.For<IFeatureChecker>();
            presetFc
                .IsEnabledAsync(
                    rootId,
                    "Identity.DashboardBuilder.Presets.Enabled",
                    Arg.Any<CancellationToken>()
                )
                .Returns(true);
            presetFc
                .GetLimitAsync(
                    rootId,
                    "Identity.DashboardBuilder.Presets.MaxSaved",
                    Arg.Any<CancellationToken>()
                )
                .Returns(1);
            var rootCaller = FakeCurrentUser
                .Authenticated()
                .WithId(adminId)
                .ForTenant(rootId)
                .WithPermissions("tenant_settings.update");

            await using var pDb1 = new SqlServerIdentityDbContext(
                opts,
                new DatabaseOptions { Provider = "Sqlite" },
                rootCaller
            );
            await using var pDb2 = new SqlServerIdentityDbContext(
                opts,
                new DatabaseOptions { Provider = "Sqlite" },
                rootCaller
            );
            var h1 = new SaveDashboardPresetCommandHandler(
                new CustomizationRepository(pDb1),
                new TenantRepository(pDb1),
                idEnc,
                new IdentityUnitOfWork(pDb1),
                rootCaller,
                CreateLocalizer(),
                presetFc
            );
            var h2 = new SaveDashboardPresetCommandHandler(
                new CustomizationRepository(pDb2),
                new TenantRepository(pDb2),
                idEnc,
                new IdentityUnitOfWork(pDb2),
                rootCaller,
                CreateLocalizer(),
                presetFc
            );
            var presetRace = await Task.WhenAll(
                h1.Handle(new SaveDashboardPresetCommand("Concurrent A"), CancellationToken.None),
                h2.Handle(new SaveDashboardPresetCommand("Concurrent B"), CancellationToken.None)
            );
            presetRace.Count(r => r.IsSuccess).Should().Be(1);
            presetRace
                .Count(r => r.IsFailure && r.Error.Code == ErrorCodes.QuotaExceeded)
                .Should()
                .Be(1);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }

    [Fact]
    public async Task QuotaCheckCallers_ExecuteQuotaVerificationInsideActiveTransaction()
    {
        var tenantId = Guid.NewGuid();
        var activeTxDepth = 0;

        IIdentityUnitOfWork CreateTrackingUow()
        {
            var uow = Substitute.For<IIdentityUnitOfWork>();
            uow.HasActiveTransaction.Returns(_ => Volatile.Read(ref activeTxDepth) > 0);
            uow.ExecuteInTransactionAsync(
                    Arg.Any<Func<CancellationToken, Task<Result<string>>>>(),
                    Arg.Any<CancellationToken>()
                )
                .Returns(async ci =>
                {
                    Interlocked.Increment(ref activeTxDepth);
                    try
                    {
                        return await ci.Arg<Func<CancellationToken, Task<Result<string>>>>()(
                            ci.Arg<CancellationToken>()
                        );
                    }
                    finally
                    {
                        Interlocked.Decrement(ref activeTxDepth);
                    }
                });
            uow.ExecuteInTransactionAsync(
                    Arg.Any<Func<CancellationToken, Task<Result<CreateOAuthApplicationResult>>>>(),
                    Arg.Any<CancellationToken>()
                )
                .Returns(async ci =>
                {
                    Interlocked.Increment(ref activeTxDepth);
                    try
                    {
                        return await ci.Arg<
                            Func<CancellationToken, Task<Result<CreateOAuthApplicationResult>>>
                        >()(ci.Arg<CancellationToken>());
                    }
                    finally
                    {
                        Interlocked.Decrement(ref activeTxDepth);
                    }
                });
            uow.ExecuteInTransactionAsync(
                    Arg.Any<Func<CancellationToken, Task<Result<Guid>>>>(),
                    Arg.Any<CancellationToken>()
                )
                .Returns(async ci =>
                {
                    Interlocked.Increment(ref activeTxDepth);
                    try
                    {
                        return await ci.Arg<Func<CancellationToken, Task<Result<Guid>>>>()(
                            ci.Arg<CancellationToken>()
                        );
                    }
                    finally
                    {
                        Interlocked.Decrement(ref activeTxDepth);
                    }
                });
            uow.ExecuteInTransactionAsync(
                    Arg.Any<Func<CancellationToken, Task<Result<TokenResponse>>>>(),
                    Arg.Any<CancellationToken>()
                )
                .Returns(async ci =>
                {
                    Interlocked.Increment(ref activeTxDepth);
                    try
                    {
                        return await ci.Arg<Func<CancellationToken, Task<Result<TokenResponse>>>>()(
                            ci.Arg<CancellationToken>()
                        );
                    }
                    finally
                    {
                        Interlocked.Decrement(ref activeTxDepth);
                    }
                });
            return uow;
        }

        // 1. CreateIdentityProviderCommandHandler checks quota inside active tx
        var idpDepth = -1;
        var idpQuota = Substitute.For<ITenantQuotaService>();
        idpQuota
            .CanCreateIdentityProviderAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                idpDepth = Volatile.Read(ref activeTxDepth);
                return Result.Failure(Error.Validation(ErrorCodes.QuotaExceeded, "Quota hit"));
            });
        var idpFeature = Substitute.For<IFeatureChecker>();
        idpFeature
            .IsEnabledAsync(
                tenantId,
                "Identity.IdentityProviders.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var idpCaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantId)
            .WithPermissions("identity_providers.create");
        var idpRes = await new CreateIdentityProviderCommandHandler(
            Substitute.For<IIdentityProviderRepository>(),
            CreateTrackingUow(),
            CreatePassthroughEncryption(),
            idpCaller,
            CreateLocalizer(),
            idpQuota,
            idpFeature
        ).Handle(
            new CreateIdentityProviderCommand(
                "Okta",
                "okta",
                "oidc",
                "https://okta.example.com",
                null,
                null,
                null,
                "cid",
                "secret",
                "openid",
                null,
                null,
                null,
                null,
                null,
                true,
                false,
                null,
                null,
                null,
                0
            ),
            CancellationToken.None
        );
        idpRes.IsFailure.Should().BeTrue();
        idpDepth.Should().Be(1);

        // 2. CreateOAuthApplicationCommandHandler checks quota inside active tx
        var oauthDepth = -1;
        var oauthQuota = Substitute.For<ITenantQuotaService>();
        oauthQuota
            .CanCreateOAuthApplicationAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                oauthDepth = Volatile.Read(ref activeTxDepth);
                return Result.Failure(Error.Validation(ErrorCodes.QuotaExceeded, "Quota hit"));
            });
        var oauthCaller = FakeCurrentUser.Authenticated().ForTenant(tenantId);
        var oauthRes = await new CreateOAuthApplicationCommandHandler(
            Substitute.For<IOpenIddictApplicationManager>(),
            CreatePassthroughEncryption(),
            oauthCaller,
            oauthQuota,
            Substitute.For<IOAuthApplicationRepository>(),
            CreateTrackingUow(),
            Microsoft.Extensions.Options.Options.Create(new BrandingSettings()),
            new ConfigurationBuilder().Build()
        ).Handle(
            new CreateOAuthApplicationCommand(
                "App",
                "oidc",
                null,
                null,
                null,
                "confidential",
                "[\"https://app.example.com/cb\"]",
                "[]",
                null,
                null,
                true,
                true,
                null,
                null,
                null,
                null
            ),
            CancellationToken.None
        );
        oauthRes.IsFailure.Should().BeTrue();
        oauthDepth.Should().Be(1);

        // 3. CloneRoleCommandHandler checks quota inside active tx
        var roleDepth = -1;
        var roleId = Guid.NewGuid();
        var roleRepo = Substitute.For<IRoleRepository>();
        roleRepo
            .GetWithPermissionsAsync(roleId, Arg.Any<CancellationToken>())
            .Returns(
                new Role
                {
                    Id = roleId,
                    TenantId = tenantId,
                    Code = "SRC",
                    NameEn = "Src",
                    NameAr = "مصدر",
                    Priority = 10,
                    RolePermissions = [],
                }
            );
        var roleQuota = Substitute.For<ITenantQuotaService>();
        roleQuota
            .CanCreateRoleAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                roleDepth = Volatile.Read(ref activeTxDepth);
                return Result.Failure(Error.Validation(ErrorCodes.QuotaExceeded, "Quota hit"));
            });
        var roleCaller = FakeCurrentUser
            .SystemProtectedAdmin()
            .ForTenant(tenantId)
            .WithPermissions("roles.create");
        var roleRes = await new CloneRoleCommandHandler(
            roleRepo,
            roleCaller,
            CreateLocalizer(),
            quotaService: roleQuota,
            unitOfWork: CreateTrackingUow()
        ).Handle(new CloneRoleCommand(roleId, "Clone", "نسخة", null, null), CancellationToken.None);
        roleRes.IsFailure.Should().BeTrue();
        roleDepth.Should().Be(1);

        // 4. RegisterCustomerAccountCommandHandler checks quota inside active tx
        var userDepth = -1;
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByCodeAsync("CLUB", Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = tenantId,
                    Name = "Club",
                    Code = "CLUB",
                    Kind = TenantKind.Customer,
                    IsActive = true,
                }
            );
        var userQuota = Substitute.For<ITenantQuotaService>();
        userQuota
            .CanCreateCustomerAccountAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                userDepth = Volatile.Read(ref activeTxDepth);
                return Result.Failure(Error.Validation(ErrorCodes.QuotaExceeded, "Quota hit"));
            });
        var userRes = await new RegisterCustomerAccountCommandHandler(
            Substitute.For<ICustomerAccountRepository>(),
            Substitute.For<IRefreshTokenRepository>(),
            tenantRepo,
            Substitute.For<IPasswordHasher>(),
            Substitute.For<ITenantPasswordValidator>(),
            Substitute.For<IPasswordMutationService>(),
            Substitute.For<IJwtService>(),
            userQuota,
            CreateTrackingUow(),
            Substitute.For<IAuditService>(),
            CreateLocalizer()
        ).Handle(
            new RegisterCustomerAccountCommand(
                "fan1",
                "P@ssw0rd!2026",
                "fan1@example.com",
                null,
                "CLUB"
            ),
            CancellationToken.None
        );
        userRes.IsFailure.Should().BeTrue();
        userDepth.Should().Be(1);
    }

    private sealed class FakeUniqueConstraintInnerException(
        string message,
        string sqlState,
        string constraintName
    ) : Exception(message)
    {
        public string SqlState { get; } = sqlState;
        public string ConstraintName { get; } = constraintName;
    }
}
