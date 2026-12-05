using API.Catalog;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Domain.Enums;
using Core.Domain.ReferenceData;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Repositories;
using Entitlements.Infrastructure.Persistence.Seeding;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace API.UnitTests.Catalog;

public sealed class EssentialCatalogReconciliationTests
{
    private sealed class StubFeatureProvider(IReadOnlyList<FeatureDefinition> items)
        : IModuleFeatureProvider
    {
        public string ModuleName => "TestMod";

        public IReadOnlyList<FeatureDefinition> GetFeatures() => items;
    }

    private sealed class StubPermissionProvider(IReadOnlyList<PermissionDefinition> items)
        : IModulePermissionProvider
    {
        public string ModuleName => "TestMod";

        public IReadOnlyList<PermissionDefinition> GetPermissions() => items;
    }

    private sealed class StubMenuProvider(
        WorkspaceDefinition ws,
        IReadOnlyList<MenuItemDefinition> items
    ) : IModuleMenuProvider
    {
        public string ModuleName => "TestMod";
        public WorkspaceDefinition Workspace => ws;

        public IReadOnlyList<MenuItemDefinition> GetMenuItems() => items;
    }

    private static (
        ServiceProvider Sp,
        IdentityDbContext IdDb,
        EntitlementsDbContext EntDb
    ) BuildHarness(
        IModulePermissionProvider[] permProviders,
        IModuleFeatureProvider[] featProviders,
        IModuleMenuProvider[] menuProviders
    )
    {
        var dbSuffix = Guid.NewGuid().ToString("N");
        var dbOpts = new DatabaseOptions { Provider = "PostgreSql" };
        var idOpts = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseInMemoryDatabase($"cat-id-{dbSuffix}")
            .Options;
        var entOpts = new DbContextOptionsBuilder<SqlServerEntitlementsDbContext>()
            .UseInMemoryDatabase($"cat-ent-{dbSuffix}")
            .Options;

        var idDb = new SqlServerIdentityDbContext(idOpts, dbOpts);
        var entDb = new SqlServerEntitlementsDbContext(entOpts, dbOpts);

        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Hash(Arg.Any<string>()).Returns("hashed-pass");

        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns("Development");

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Bootstrap:SuperAdminPassword"] = "BootSuperPass!123",
                    ["Bootstrap:ScripeAdminPassword"] = "BootScripePass!123",
                }
            )
            .Build();

        var tenantResolver = Substitute.For<ITenantInfoResolver>();
        tenantResolver
            .GetByCodeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                var code = ci.ArgAt<string>(0);
                var ct = ci.ArgAt<CancellationToken>(1);
                return idDb
                    .Tenants.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(t => t.Code == code)
                    .Select(t => new TenantBasicInfo(
                        t.Id,
                        t.Name,
                        t.Code,
                        null,
                        null,
                        null,
                        null,
                        t.Kind == TenantKind.Internal,
                        null,
                        t.IsActive,
                        t.IsSuspended,
                        t.IsDeleted
                    ))
                    .FirstOrDefaultAsync(ct);
            });
        tenantResolver
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                var id = ci.ArgAt<Guid>(0);
                var ct = ci.ArgAt<CancellationToken>(1);
                return idDb
                    .Tenants.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(t => t.Id == id)
                    .Select(t => new TenantBasicInfo(
                        t.Id,
                        t.Name,
                        t.Code,
                        null,
                        null,
                        null,
                        null,
                        t.Kind == TenantKind.Internal,
                        null,
                        t.IsActive,
                        t.IsSuspended,
                        t.IsDeleted
                    ))
                    .FirstOrDefaultAsync(ct);
            });

        var services = new ServiceCollection();
        services.AddSingleton<IdentityDbContext>(idDb);
        services.AddSingleton<EntitlementsDbContext>(entDb);
        services.AddSingleton(hasher);
        services.AddSingleton(env);
        services.AddSingleton(tenantResolver);
        services.AddSingleton<IConfiguration>(config);
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton<ILogger<EssentialCatalogSyncService>>(
            NullLogger<EssentialCatalogSyncService>.Instance
        );
        services.AddSingleton<IEntitlementsUnitOfWork>(new EntitlementsUnitOfWork(entDb));
        services.AddSingleton<IFeatureRepository>(new FeatureRepository(entDb));
        services.AddSingleton<IEditionRepository>(new EditionRepository(entDb));
        services.AddSingleton<IEditionPriceRepository>(new EditionPriceRepository(entDb));
        services.AddSingleton<IEditionCategoryRepository>(new EditionCategoryRepository(entDb));

        foreach (var p in permProviders)
            services.AddSingleton(p);
        foreach (var f in featProviders)
            services.AddSingleton(f);
        foreach (var m in menuProviders)
            services.AddSingleton(m);

        services.AddScoped<EssentialCatalogDiscoveryService>();
        services.AddScoped<EssentialCatalogDiffService>();
        services.AddScoped<EssentialCatalogSyncService>();

        return (services.BuildServiceProvider(), idDb, entDb);
    }

    [Fact]
    public async Task FeatureAndPermissionSeeders_MigrateRenamedFrom_PreserveCustomGrants_AndPruneOrphans()
    {
        var (sp, idDb, entDb) = BuildHarness(
            [
                new StubPermissionProvider([
                    new(
                        "new-res",
                        "view",
                        "New desc",
                        "وصف جديد",
                        "View New",
                        "عرض الجديد",
                        Category: "General",
                        RequiredModule: "TestMod",
                        RenamedFrom: ["old-res.view"]
                    ),
                    new(
                        "platform-ops",
                        "manage",
                        "Plat",
                        "منصة",
                        "Plat Ops",
                        "منصة",
                        Category: "Platform",
                        RequiredModule: "Identity",
                        PlatformOnly: true
                    ),
                ]),
            ],
            [
                new StubFeatureProvider([
                    new(
                        "TestMod.ModernFlag",
                        "Modern Flag",
                        "حديث",
                        ValueType: "Boolean",
                        DefaultValue: "true",
                        RenamedFrom: ["TestMod.LegacyFlag"]
                    ),
                ]),
            ],
            []
        );

        var tenantId = Guid.NewGuid();
        var oldFeat = new Feature
        {
            Id = Guid.NewGuid(),
            Name = "TestMod.LegacyFlag",
            Module = "TestMod",
            ValueType = FeatureValueType.Boolean,
            DefaultValue = "false",
            IsSystem = true,
            IsActive = true,
        };
        var orphanFeat = new Feature
        {
            Id = Guid.NewGuid(),
            Name = "TestMod.Orphaned",
            Module = "TestMod",
            ValueType = FeatureValueType.Boolean,
            DefaultValue = "true",
            IsSystem = true,
            IsActive = true,
        };
        var customFeat = new Feature
        {
            Id = Guid.NewGuid(),
            Name = "Custom.TenantFeature",
            Module = "Custom",
            ValueType = FeatureValueType.Boolean,
            DefaultValue = "true",
            IsSystem = false,
            IsActive = true,
        };
        await entDb.Features.AddRangeAsync(oldFeat, orphanFeat, customFeat);
        await entDb.TenantFeatureOverrides.AddAsync(
            new TenantFeatureOverride
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                FeatureId = oldFeat.Id,
                Value = "true",
                IsActive = true,
            }
        );
        await entDb.SaveChangesAsync();

        var customRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Code = "CUSTOM_ROLE",
            NameEn = "Custom Role",
            NameAr = "دور",
            IsSystem = false,
            IsActive = true,
        };
        var oldPerm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "old-res",
            Action = "view",
            IsSystem = true,
            IsActive = true,
        };
        var orphanPerm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "stale-res",
            Action = "delete",
            IsSystem = true,
            IsActive = true,
        };
        await idDb.Roles.AddAsync(customRole);
        await idDb.Permissions.AddRangeAsync(oldPerm, orphanPerm);
        await idDb.Set<RolePermission>()
            .AddAsync(
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = customRole.Id,
                    PermissionId = oldPerm.Id,
                    ScopeOverride = "own_tenant",
                    IsActive = true,
                }
            );
        await idDb.SaveChangesAsync();

        await FeatureSeeder.SeedAsync(sp, pruneOrphans: true);
        var activePerms = await PermissionSeeder.SyncFromProvidersAsync(
            idDb,
            sp.GetServices<IModulePermissionProvider>(),
            NullLogger.Instance,
            CancellationToken.None,
            pruneOrphans: true
        );

        (await entDb.Features.IgnoreQueryFilters().SingleAsync(f => f.Id == oldFeat.Id))
            .Name.Should()
            .Be("TestMod.ModernFlag");
        (await entDb.Features.IgnoreQueryFilters().SingleAsync(f => f.Id == orphanFeat.Id))
            .IsDeleted.Should()
            .BeTrue();
        (await entDb.Features.IgnoreQueryFilters().SingleAsync(f => f.Id == customFeat.Id))
            .IsDeleted.Should()
            .BeFalse();

        (await idDb.Permissions.IgnoreQueryFilters().SingleAsync(p => p.Id == oldPerm.Id))
            .Resource.Should()
            .Be("new-res");
        (await idDb.Permissions.IgnoreQueryFilters().SingleAsync(p => p.Id == orphanPerm.Id))
            .IsDeleted.Should()
            .BeTrue();
        activePerms.Should().HaveCount(2);

        var preservedCustomGrant = await idDb.Set<RolePermission>()
            .SingleAsync(rp => rp.RoleId == customRole.Id);
        preservedCustomGrant.PermissionId.Should().Be(oldPerm.Id);
    }

    [Fact]
    public async Task EssentialCatalogSyncService_DetectsDrift_ReconcilesAllDomains_AndIsIdempotent()
    {
        var ws = new WorkspaceDefinition(
            "test-ws",
            "Test Workspace",
            "مساحة",
            "Layers",
            10,
            Type: Core.Application.Abstractions.Seeding.WorkspaceType.Module
        );
        var menus = new[]
        {
            new MenuItemDefinition(
                "test-home",
                "Test Home",
                "الرئيسية",
                "/test",
                "Home",
                1,
                "new-res",
                "TestMod.Access",
                RenamedFrom: ["legacy-home"]
            ),
        };
        var feats = new[]
        {
            new FeatureDefinition(
                "TestMod.Access",
                "Test Access",
                "وصول",
                ValueType: "Boolean",
                DefaultValue: "false"
            ),
        };
        var perms = new[]
        {
            new PermissionDefinition(
                "new-res",
                "view",
                "View",
                "عرض",
                "View",
                "عرض",
                "General",
                "TestMod",
                "TestMod.Access"
            ),
            new PermissionDefinition(
                "sys-only",
                "audit",
                "Audit",
                "تدقيق",
                "Audit",
                "تدقيق",
                "System",
                "Identity",
                PlatformOnly: true
            ),
        };

        var (sp, idDb, entDb) = BuildHarness(
            [new StubPermissionProvider(perms)],
            [new StubFeatureProvider(feats)],
            [new StubMenuProvider(ws, menus)]
        );

        // Seed a legacy menu slug with an existing RoleMenuItem grant and a stale orphan menu
        var legacyRole = new Role
        {
            Id = Guid.NewGuid(),
            Code = "TENANT_MOD",
            NameEn = "Mod",
            NameAr = "مشرف",
            IsSystem = false,
            IsActive = true,
        };
        var legacyMenu = new MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "legacy-home",
            NameEn = "Old",
            NameAr = "قديم",
            Order = 1,
            IsSystem = true,
            IsActive = true,
        };
        var orphanMenu = new MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "removed-menu",
            NameEn = "Dead",
            NameAr = "محذوف",
            Order = 99,
            IsSystem = true,
            IsActive = true,
        };
        await idDb.Roles.AddAsync(legacyRole);
        await idDb.MenuItems.AddRangeAsync(legacyMenu, orphanMenu);
        await idDb.RoleMenuItems.AddAsync(
            new RoleMenuItem
            {
                Id = Guid.NewGuid(),
                RoleId = legacyRole.Id,
                MenuItemId = legacyMenu.Id,
            }
        );
        await idDb.SaveChangesAsync();

        var sync = sp.GetRequiredService<EssentialCatalogSyncService>();
        var dryReport = await sync.SyncAsync(pruneOrphans: false, dryRun: true);
        dryReport.Applied.Should().BeFalse();
        dryReport.Before.HasDrift.Should().BeTrue();
        dryReport.After.HasDrift.Should().BeTrue();

        var firstSync = await sync.SyncAsync(pruneOrphans: true, dryRun: false);
        firstSync.Applied.Should().BeTrue();
        firstSync.After.HasDrift.Should().BeFalse();
        firstSync.After.ScripeInternalHealth.TenantExists.Should().BeTrue();
        firstSync.After.ScripeInternalHealth.InternalRolePermissionCount.Should().Be(1);
        firstSync.After.ScripeInternalHealth.SystemSuperAdminPermissionCount.Should().Be(2);
        firstSync
            .After.ScripeInternalHealth.HasActiveLifetimeInternalSubscription.Should()
            .BeTrue();

        (await idDb.MenuItems.IgnoreQueryFilters().SingleAsync(m => m.Id == legacyMenu.Id))
            .Slug.Should()
            .Be("test-home");
        (await idDb.MenuItems.IgnoreQueryFilters().SingleAsync(m => m.Id == orphanMenu.Id))
            .IsDeleted.Should()
            .BeTrue();

        var secondSync = await sync.SyncAsync(pruneOrphans: true, dryRun: false);
        secondSync.After.HasDrift.Should().BeFalse();
        secondSync.After.TotalChanges.Should().Be(0);
    }
}
