using AstraFlow.Assertions;
using Core.Application.Abstractions.Seeding;
using Identity.Application.Tests.TestSupport;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Seeding;

/// <summary>
/// <c>MenuItemSeeder.SyncFromProvidersAsync</c> silently dropped <c>MenuItemDefinition.FeatureFlag</c>
/// on both the insert and the update path -- neither the new-<c>MenuItem</c> construction nor the
/// system-item diff block ever read it. Live consequence: <c>GetAuthorizedNavigationQueryHandler.IsVisible</c> skips
/// its feature-flag gate entirely when <c>MenuItem.FeatureFlag</c> is null/empty
/// (<c>!string.IsNullOrEmpty(item.FeatureFlag) &amp;&amp; ...</c>), so every menu item any provider
/// declared a <c>FeatureFlag</c> on -- Plugins, WorkManagement, CatalogPricing, CustomFields,
/// Analytics, Compliance, Hrms, PartyKernel, FacilityOperations, Marketplace, OrganizationCore, and
/// ResourceSchedulingBooking, at the time this test was written -- showed to every admin holding the
/// underlying Resource permission regardless of whether the tenant had the feature enabled.
/// </summary>
public sealed class MenuItemSeederTests
{
    private sealed class FakeMenuProvider : IModuleMenuProvider
    {
        private readonly IReadOnlyList<MenuItemDefinition> _items;
        public string ModuleName => "Fake";
        public WorkspaceDefinition Workspace { get; } = new("fake-workspace", "Fake", "وهمي");

        public FakeMenuProvider(IReadOnlyList<MenuItemDefinition> items) => _items = items;

        public IReadOnlyList<MenuItemDefinition> GetMenuItems() => _items;
    }

    private static readonly ILogger Logger = Substitute.For<ILogger>();

    [Fact]
    public async Task Sync_ShouldPersistFeatureFlag_OnANewlyInsertedMenuItem()
    {
        await using var context = IdentityTestDbContextFactory.Create(tenantId: null);
        var provider = new FakeMenuProvider([
            new MenuItemDefinition(
                "fake-item",
                "Fake Item",
                "بند وهمي",
                FeatureFlag: "Fake.Enabled"
            ),
        ]);

        await MenuItemSeeder.SyncFromProvidersAsync(
            context,
            [provider],
            Logger,
            CancellationToken.None
        );

        var saved = await context.MenuItems.SingleAsync(m => m.Slug == "fake-item");
        saved.FeatureFlag.Should().Be("Fake.Enabled");
    }

    [Fact]
    public async Task Sync_ShouldUpdateFeatureFlag_OnAnExistingSystemMenuItem()
    {
        // The update path is the one that matters most in production: every real deploy re-runs the
        // seeder against ALREADY-SEEDED rows on every startup, so a provider that changes its
        // FeatureFlag (or sets one where there previously was none) must have that change actually
        // reach the row -- not just the first-ever insert, which a narrower fix could have covered
        // while leaving this path broken.
        await using var context = IdentityTestDbContextFactory.Create(
            tenantId: null,
            databaseName: "menu-flag-update"
        );
        var v1 = new FakeMenuProvider([
            new MenuItemDefinition("fake-item", "Fake Item", "بند وهمي", FeatureFlag: null),
        ]);
        await MenuItemSeeder.SyncFromProvidersAsync(context, [v1], Logger, CancellationToken.None);
        (await context.MenuItems.SingleAsync(m => m.Slug == "fake-item"))
            .FeatureFlag.Should()
            .BeNull();

        await using var context2 = IdentityTestDbContextFactory.Create(
            tenantId: null,
            databaseName: "menu-flag-update"
        );
        var v2 = new FakeMenuProvider([
            new MenuItemDefinition(
                "fake-item",
                "Fake Item",
                "بند وهمي",
                FeatureFlag: "Fake.Enabled"
            ),
        ]);
        await MenuItemSeeder.SyncFromProvidersAsync(context2, [v2], Logger, CancellationToken.None);

        var updated = await context2.MenuItems.SingleAsync(m => m.Slug == "fake-item");
        updated.FeatureFlag.Should().Be("Fake.Enabled");
    }

    [Fact]
    public async Task MigrateLegacyDashboard_ShouldRePointRolesAndOverridesAndSoftDeleteLegacyDashboard()
    {
        await using var context = IdentityTestDbContextFactory.Create(
            tenantId: null,
            databaseName: "dashboard-migration-test"
        );
        var adminWorkspace = new Identity.Domain.Entities.Workspace
        {
            Id = Guid.NewGuid(),
            Key = "admin",
            NameEn = "Administration",
            NameAr = "الإدارة",
            IsActive = true,
        };
        await context.Workspaces.AddAsync(adminWorkspace);

        var overviewItem = new Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "overview",
            NameEn = "Overview",
            NameAr = "نظرة عامة",
            WorkspaceId = adminWorkspace.Id,
            IsSystem = true,
            IsActive = true,
        };
        var dashboardItem = new Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "dashboard",
            NameEn = "System Dashboard",
            NameAr = "لوحة مراقبة النظام",
            WorkspaceId = adminWorkspace.Id,
            IsSystem = true,
            IsActive = true,
        };
        await context.MenuItems.AddRangeAsync(overviewItem, dashboardItem);

        var roleId = Guid.NewGuid();
        var roleMenuItem = new Identity.Domain.Entities.RoleMenuItem
        {
            Id = Guid.NewGuid(),
            RoleId = roleId,
            MenuItemId = dashboardItem.Id,
        };
        await context.RoleMenuItems.AddAsync(roleMenuItem);

        var tenantId = Guid.NewGuid();
        var tenantOverride = new Identity.Domain.Entities.TenantMenuOverride
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            MenuItemId = dashboardItem.Id,
            Scope = Identity.Domain.Entities.MenuOverrideScope.Tenant,
            NameEnOverride = "System Dashboard",
            IsHidden = true,
        };
        await context.TenantMenuOverrides.AddAsync(tenantOverride);
        await context.SaveChangesAsync();

        // Act
        await MenuItemSeeder.MigrateLegacyDashboardMenuItemAsync(
            context,
            Logger,
            CancellationToken.None
        );

        // Assert
        var migratedDashboard = await context
            .MenuItems.IgnoreQueryFilters()
            .SingleAsync(m => m.Id == dashboardItem.Id);
        migratedDashboard.IsDeleted.Should().BeTrue();
        migratedDashboard.IsActive.Should().BeFalse();

        var migratedRoleItem = await context.RoleMenuItems.IgnoreQueryFilters().SingleAsync();
        migratedRoleItem.MenuItemId.Should().Be(overviewItem.Id);
        migratedRoleItem.RoleId.Should().Be(roleId);

        var migratedOverride = await context.TenantMenuOverrides.IgnoreQueryFilters().SingleAsync();
        migratedOverride.MenuItemId.Should().Be(overviewItem.Id);
        migratedOverride.NameEnOverride.Should().BeNull();
        migratedOverride.IsHidden.Should().BeFalse();
    }

    [Fact]
    public async Task RetireLegacyCustomizationMenuItems_ShouldSoftRetireStaleSlugsAndClearLandingTargets_Idempotently()
    {
        await using var context = IdentityTestDbContextFactory.Create(
            tenantId: null,
            databaseName: "legacy-customization-retirement-test"
        );
        var adminWorkspace = new Identity.Domain.Entities.Workspace
        {
            Id = Guid.NewGuid(),
            Key = "admin",
            NameEn = "Administration",
            NameAr = "الإدارة",
            IsActive = true,
        };
        await context.Workspaces.AddAsync(adminWorkspace);

        var legacyItems = new[]
        {
            new Identity.Domain.Entities.MenuItem
            {
                Id = Guid.NewGuid(),
                Slug = "menus",
                NameEn = "Menus",
                NameAr = "القوائم",
                Href = "/customization/menus",
                WorkspaceId = adminWorkspace.Id,
                IsSystem = true,
                IsActive = true,
            },
            new Identity.Domain.Entities.MenuItem
            {
                Id = Guid.NewGuid(),
                Slug = "theme-management",
                NameEn = "Themes",
                NameAr = "السمات",
                Href = "/customization/themes",
                WorkspaceId = adminWorkspace.Id,
                IsSystem = true,
                IsActive = true,
            },
            new Identity.Domain.Entities.MenuItem
            {
                Id = Guid.NewGuid(),
                Slug = "theme-gallery",
                NameEn = "Theme Gallery",
                NameAr = "معرض السمات",
                Href = "/customization/gallery",
                WorkspaceId = adminWorkspace.Id,
                IsSystem = true,
                IsActive = true,
            },
            new Identity.Domain.Entities.MenuItem
            {
                Id = Guid.NewGuid(),
                Slug = "customizer-studio",
                NameEn = "Customizer Studio",
                NameAr = "استوديو التخصيص",
                Href = "/customizer",
                WorkspaceId = adminWorkspace.Id,
                IsSystem = true,
                IsActive = true,
            },
            new Identity.Domain.Entities.MenuItem
            {
                Id = Guid.NewGuid(),
                Slug = "custom-keep",
                NameEn = "Custom Keep",
                NameAr = "مخصص",
                Href = "/custom/keep",
                WorkspaceId = adminWorkspace.Id,
                IsSystem = false,
                IsActive = true,
            },
        };
        await context.MenuItems.AddRangeAsync(legacyItems);

        var role = new Identity.Domain.Entities.Role
        {
            Id = Guid.NewGuid(),
            Code = "THEME_EDITOR",
            NameEn = "Theme Editor",
            NameAr = "محرر السمات",
            DefaultLandingTarget = "menu:theme-gallery",
            IsLandingEnforced = true,
        };
        var studioRole = new Identity.Domain.Entities.Role
        {
            Id = Guid.NewGuid(),
            Code = "STUDIO_EDITOR",
            NameEn = "Studio Editor",
            NameAr = "محرر الاستوديو",
            DefaultLandingTarget = "menu:customizer-studio",
            IsLandingEnforced = true,
        };
        await context.Roles.AddRangeAsync(role, studioRole);
        await context.SaveChangesAsync();

        await MenuItemSeeder.RetireLegacyCustomizationMenuItemsAsync(
            context,
            Logger,
            CancellationToken.None
        );
        await MenuItemSeeder.RetireLegacyCustomizationMenuItemsAsync(
            context,
            Logger,
            CancellationToken.None
        );

        var persisted = await context.MenuItems.IgnoreQueryFilters().ToListAsync();
        foreach (
            var slug in new[] { "menus", "theme-management", "theme-gallery", "customizer-studio" }
        )
        {
            var retired = persisted.Single(m => m.Slug == slug);
            retired.IsDeleted.Should().BeTrue();
            retired.IsActive.Should().BeFalse();
        }

        var kept = persisted.Single(m => m.Slug == "custom-keep");
        kept.IsDeleted.Should().BeFalse();
        kept.IsActive.Should().BeTrue();

        var updatedRole = await context
            .Roles.IgnoreQueryFilters()
            .SingleAsync(r => r.Id == role.Id);
        updatedRole.DefaultLandingTarget.Should().BeNull();
        updatedRole.IsLandingEnforced.Should().BeFalse();

        var updatedStudioRole = await context
            .Roles.IgnoreQueryFilters()
            .SingleAsync(r => r.Id == studioRole.Id);
        updatedStudioRole.DefaultLandingTarget.Should().BeNull();
        updatedStudioRole.IsLandingEnforced.Should().BeFalse();
    }

    private sealed class NamedFakeMenuProvider(
        string moduleName,
        WorkspaceDefinition workspace,
        IReadOnlyList<MenuItemDefinition> items
    ) : IModuleMenuProvider
    {
        public string ModuleName => moduleName;
        public WorkspaceDefinition Workspace => workspace;

        public IReadOnlyList<MenuItemDefinition> GetMenuItems() => items;
    }

    [Fact]
    public async Task Sync_ShouldReassignWorkManagementMenuItemsToDecoupledWorkspace_PreservingIdsAndOverrides()
    {
        await using var context = IdentityTestDbContextFactory.Create(
            tenantId: null,
            databaseName: "work-management-workspace-move-test"
        );
        var hrmsWs = new WorkspaceDefinition(
            Key: "hrms",
            NameEn: "Staff Management",
            NameAr: "إدارة الموارد البشرية",
            Type: WorkspaceType.Module,
            ContextScope: WorkspaceContextScope.TenantOnly,
            FeatureFlag: "Hrms.Access",
            HomeRoute: "/hrms"
        );
        var wmWs = new WorkspaceDefinition(
            Key: "work-management",
            NameEn: "Work Management",
            NameAr: "إدارة العمل",
            Type: WorkspaceType.Module,
            ContextScope: WorkspaceContextScope.TenantOnly,
            FeatureFlag: "WorkManagement.Access",
            HomeRoute: "/work-items"
        );
        var groupDef = new MenuItemDefinition(
            Slug: "work-management-group",
            NameEn: "Work Management",
            NameAr: "إدارة العمل",
            FeatureFlag: "WorkManagement.Access",
            Children:
            [
                new MenuItemDefinition(
                    Slug: "work-items",
                    NameEn: "Work Items",
                    NameAr: "عناصر العمل",
                    Route: "/work-items",
                    Resource: "work-items"
                ),
            ]
        );

        var initialProvider = new NamedFakeMenuProvider("WorkManagement", hrmsWs, [groupDef]);
        await WorkspaceSeeder.SyncAsync(context, [initialProvider], Logger, CancellationToken.None);
        await MenuItemSeeder.SyncFromProvidersAsync(
            context,
            [initialProvider],
            Logger,
            CancellationToken.None
        );

        var originalItem = await context.MenuItems.SingleAsync(m => m.Slug == "work-items");
        var tenantId = Guid.NewGuid();
        await context.TenantMenuOverrides.AddAsync(
            new Identity.Domain.Entities.TenantMenuOverride
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                MenuItemId = originalItem.Id,
                Scope = Identity.Domain.Entities.MenuOverrideScope.Tenant,
                NameEnOverride = "Tasks",
            }
        );
        await context.SaveChangesAsync();

        var decoupledProvider = new NamedFakeMenuProvider("WorkManagement", wmWs, [groupDef]);
        await WorkspaceSeeder.SyncAsync(
            context,
            [decoupledProvider],
            Logger,
            CancellationToken.None
        );
        await MenuItemSeeder.SyncFromProvidersAsync(
            context,
            [decoupledProvider],
            Logger,
            CancellationToken.None
        );

        var movedWs = await context.Workspaces.SingleAsync(w => w.Key == "work-management");
        var movedItem = await context.MenuItems.SingleAsync(m => m.Slug == "work-items");
        movedItem.Id.Should().Be(originalItem.Id);
        movedItem.WorkspaceId.Should().Be(movedWs.Id);

        var preservedOverride = await context
            .TenantMenuOverrides.IgnoreQueryFilters()
            .SingleAsync(o => o.TenantId == tenantId);
        preservedOverride.MenuItemId.Should().Be(originalItem.Id);
        preservedOverride.NameEnOverride.Should().Be("Tasks");
    }

    [Fact]
    public async Task RetireLegacyMediaPlaceholderMenuItems_ShouldSoftRetireMediaGroupAndLeafAndClearLandingTargets_Idempotently()
    {
        await using var context = IdentityTestDbContextFactory.Create(
            tenantId: null,
            databaseName: "legacy-media-placeholder-retirement-test"
        );
        var adminWorkspace = new Identity.Domain.Entities.Workspace
        {
            Id = Guid.NewGuid(),
            Key = "admin",
            NameEn = "Administration",
            NameAr = "الإدارة",
            IsActive = true,
        };
        await context.Workspaces.AddAsync(adminWorkspace);

        var mediaGroup = new Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "media-group",
            NameEn = "Media Library",
            NameAr = "مكتبة الوسائط",
            WorkspaceId = adminWorkspace.Id,
            IsSystem = true,
            IsActive = true,
        };
        var mediaLeaf = new Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "media",
            NameEn = "Media Library",
            NameAr = "مكتبة الوسائط",
            Href = "/media",
            ParentMenuItemId = mediaGroup.Id,
            WorkspaceId = adminWorkspace.Id,
            IsSystem = true,
            IsActive = true,
        };
        var customKeep = new Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "custom-media-keep",
            NameEn = "Custom Media Keep",
            NameAr = "وسائط مخصصة",
            Href = "/custom/media",
            WorkspaceId = adminWorkspace.Id,
            IsSystem = false,
            IsActive = true,
        };
        await context.MenuItems.AddRangeAsync(mediaGroup, mediaLeaf, customKeep);

        var role = new Identity.Domain.Entities.Role
        {
            Id = Guid.NewGuid(),
            Code = "MEDIA_LIBRARIAN",
            NameEn = "Media Librarian",
            NameAr = "أمين الوسائط",
            DefaultLandingTarget = "menu:media",
            IsLandingEnforced = true,
        };
        await context.Roles.AddAsync(role);
        await context.SaveChangesAsync();

        await MenuItemSeeder.RetireLegacyMediaPlaceholderMenuItemsAsync(
            context,
            Logger,
            CancellationToken.None
        );
        await MenuItemSeeder.RetireLegacyMediaPlaceholderMenuItemsAsync(
            context,
            Logger,
            CancellationToken.None
        );

        var persisted = await context.MenuItems.IgnoreQueryFilters().ToListAsync();
        foreach (var slug in new[] { "media-group", "media" })
        {
            var retired = persisted.Single(m => m.Slug == slug);
            retired.IsDeleted.Should().BeTrue();
            retired.IsActive.Should().BeFalse();
        }

        var kept = persisted.Single(m => m.Slug == "custom-media-keep");
        kept.IsDeleted.Should().BeFalse();
        kept.IsActive.Should().BeTrue();

        var updatedRole = await context
            .Roles.IgnoreQueryFilters()
            .SingleAsync(r => r.Id == role.Id);
        updatedRole.DefaultLandingTarget.Should().BeNull();
        updatedRole.IsLandingEnforced.Should().BeFalse();
    }

    [Fact]
    public async Task RetireLegacyMediaPlaceholderMenuItems_ShouldReparentSurvivingChildren_AndPreserveActiveCustomSlugLandingTargets()
    {
        await using var context = IdentityTestDbContextFactory.Create(
            tenantId: null,
            databaseName: "legacy-media-reparent-and-custom-slug-test"
        );
        var adminWorkspace = new Identity.Domain.Entities.Workspace
        {
            Id = Guid.NewGuid(),
            Key = "admin",
            NameEn = "Administration",
            NameAr = "الإدارة",
            IsActive = true,
        };
        await context.Workspaces.AddAsync(adminWorkspace);

        var survivingParent = new Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "custom-root",
            NameEn = "Custom Root",
            NameAr = "جذر مخصص",
            WorkspaceId = adminWorkspace.Id,
            IsSystem = false,
            IsActive = true,
        };
        var systemMediaGroup = new Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "media-group",
            NameEn = "Media Library",
            NameAr = "مكتبة الوسائط",
            WorkspaceId = adminWorkspace.Id,
            IsSystem = true,
            IsActive = true,
        };
        var systemMediaLeaf = new Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "media",
            NameEn = "Media Library",
            NameAr = "مكتبة الوسائط",
            Href = "/media",
            ParentMenuItemId = systemMediaGroup.Id,
            WorkspaceId = adminWorkspace.Id,
            IsSystem = true,
            IsActive = true,
        };
        var nestedCustomChild = new Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "custom-media-child",
            NameEn = "Custom Media Child",
            NameAr = "عنصر وسائط مخصص",
            Href = "/custom/media-child",
            ParentMenuItemId = systemMediaLeaf.Id,
            WorkspaceId = adminWorkspace.Id,
            IsSystem = false,
            IsActive = true,
        };
        var customMediaOwner = new Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "media",
            NameEn = "Custom Media Portal",
            NameAr = "بوابة الوسائط المخصصة",
            Href = "/custom/media-portal",
            ParentMenuItemId = survivingParent.Id,
            WorkspaceId = adminWorkspace.Id,
            IsSystem = false,
            IsActive = true,
        };
        var roleOnCustomMedia = new Identity.Domain.Entities.Role
        {
            Id = Guid.NewGuid(),
            Code = "CUSTOM_MEDIA_ROLE",
            NameEn = "Custom Media Role",
            NameAr = "دور الوسائط المخصص",
            DefaultLandingTarget = "menu:media",
            IsLandingEnforced = true,
        };
        var roleOnRetiredGroup = new Identity.Domain.Entities.Role
        {
            Id = Guid.NewGuid(),
            Code = "RETIRED_GROUP_ROLE",
            NameEn = "Retired Group Role",
            NameAr = "دور المجموعة المتقاعدة",
            DefaultLandingTarget = "menu:media-group",
            IsLandingEnforced = true,
        };

        await context.MenuItems.AddRangeAsync(
            survivingParent,
            systemMediaGroup,
            systemMediaLeaf,
            nestedCustomChild,
            customMediaOwner
        );
        await context.Roles.AddRangeAsync(roleOnCustomMedia, roleOnRetiredGroup);
        await context.SaveChangesAsync();

        await MenuItemSeeder.RetireLegacyMediaPlaceholderMenuItemsAsync(
            context,
            Logger,
            CancellationToken.None
        );

        var persistedItems = await context.MenuItems.IgnoreQueryFilters().ToListAsync();
        persistedItems.Single(m => m.Id == systemMediaGroup.Id).IsDeleted.Should().BeTrue();
        persistedItems.Single(m => m.Id == systemMediaLeaf.Id).IsDeleted.Should().BeTrue();
        persistedItems.Single(m => m.Id == customMediaOwner.Id).IsDeleted.Should().BeFalse();

        // Child under media -> media-group walks past both retired ancestors to root (null).
        persistedItems
            .Single(m => m.Id == nestedCustomChild.Id)
            .ParentMenuItemId.Should()
            .BeNull();
        persistedItems
            .Single(m => m.Id == customMediaOwner.Id)
            .ParentMenuItemId.Should()
            .Be(survivingParent.Id);

        // Role landing target pointing to live custom "media" slug is preserved; retired "media-group" is cleared.
        var keptRole = await context
            .Roles.IgnoreQueryFilters()
            .SingleAsync(r => r.Id == roleOnCustomMedia.Id);
        keptRole.DefaultLandingTarget.Should().Be("menu:media");
        keptRole.IsLandingEnforced.Should().BeTrue();

        var clearedRole = await context
            .Roles.IgnoreQueryFilters()
            .SingleAsync(r => r.Id == roleOnRetiredGroup.Id);
        clearedRole.DefaultLandingTarget.Should().BeNull();
        clearedRole.IsLandingEnforced.Should().BeFalse();
    }

    [Fact]
    public async Task SyncFromProviders_WithPruneOrphans_ShouldReparentCustomChildrenOfCustomizerStudio_AndPreserveLiveCustomSlugLandingTargets()
    {
        await using var context = IdentityTestDbContextFactory.Create(
            tenantId: null,
            databaseName: "sync-prune-customizer-studio-test"
        );
        var adminWorkspace = new Identity.Domain.Entities.Workspace
        {
            Id = Guid.NewGuid(),
            Key = "admin",
            NameEn = "Administration",
            NameAr = "الإدارة",
            IsActive = true,
        };
        await context.Workspaces.AddAsync(adminWorkspace);

        var systemGroup = new Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "system-group",
            NameEn = "System Settings",
            NameAr = "إعدادات النظام",
            WorkspaceId = adminWorkspace.Id,
            IsSystem = true,
            IsActive = true,
        };
        var legacyCustomizerStudio = new Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "customizer-studio",
            NameEn = "Customizer Studio",
            NameAr = "استوديو التخصيص",
            Href = "/customizer",
            ParentMenuItemId = systemGroup.Id,
            WorkspaceId = adminWorkspace.Id,
            Resource = "tenant_settings",
            FeatureFlag = "Tenancy.Settings.Enabled",
            RequiresTenantContext = true,
            IsSystem = true,
            IsActive = true,
        };
        var customChildUnderStudio = new Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "club-brand-guidelines",
            NameEn = "Brand Guidelines",
            NameAr = "إرشادات العلامة التجارية",
            Href = "/custom/brand-guidelines",
            ParentMenuItemId = legacyCustomizerStudio.Id,
            WorkspaceId = adminWorkspace.Id,
            IsSystem = false,
            IsActive = true,
        };
        var liveCustomThemeGallery = new Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "theme-gallery",
            NameEn = "Custom Theme Showcase",
            NameAr = "معرض مخصص",
            Href = "/custom/theme-showcase",
            ParentMenuItemId = systemGroup.Id,
            WorkspaceId = adminWorkspace.Id,
            IsSystem = false,
            IsActive = true,
        };

        var studioRole = new Identity.Domain.Entities.Role
        {
            Id = Guid.NewGuid(),
            Code = "STUDIO_PRUNE_ROLE",
            NameEn = "Studio Prune Role",
            NameAr = "دور الاستوديو",
            DefaultLandingTarget = "menu:customizer-studio",
            IsLandingEnforced = true,
        };
        var customGalleryRole = new Identity.Domain.Entities.Role
        {
            Id = Guid.NewGuid(),
            Code = "CUSTOM_GALLERY_ROLE",
            NameEn = "Custom Gallery Role",
            NameAr = "دور المعرض المخصص",
            DefaultLandingTarget = "menu:theme-gallery",
            IsLandingEnforced = true,
        };

        await context.MenuItems.AddRangeAsync(
            systemGroup,
            legacyCustomizerStudio,
            customChildUnderStudio,
            liveCustomThemeGallery
        );
        await context.Roles.AddRangeAsync(studioRole, customGalleryRole);
        await context.SaveChangesAsync();

        await MenuItemSeeder.SyncFromProvidersAsync(
            context,
            [new IdentityMenuProvider()],
            Logger,
            CancellationToken.None,
            pruneOrphans: true
        );

        var persistedItems = await context.MenuItems.IgnoreQueryFilters().ToListAsync();
        var retiredStudio = persistedItems.Single(m => m.Id == legacyCustomizerStudio.Id);
        retiredStudio.IsDeleted.Should().BeTrue();
        retiredStudio.IsActive.Should().BeFalse();

        var reparentedChild = persistedItems.Single(m => m.Id == customChildUnderStudio.Id);
        reparentedChild.IsDeleted.Should().BeFalse();
        reparentedChild.IsActive.Should().BeTrue();
        reparentedChild.ParentMenuItemId.Should().Be(systemGroup.Id);
        reparentedChild.Resource.Should().Be("tenant_settings");
        reparentedChild.FeatureFlag.Should().Be("Tenancy.Settings.Enabled");
        reparentedChild.RequiresTenantContext.Should().BeTrue();

        var clearedStudioRole = await context
            .Roles.IgnoreQueryFilters()
            .SingleAsync(r => r.Id == studioRole.Id);
        clearedStudioRole.DefaultLandingTarget.Should().BeNull();
        clearedStudioRole.IsLandingEnforced.Should().BeFalse();

        var preservedCustomRole = await context
            .Roles.IgnoreQueryFilters()
            .SingleAsync(r => r.Id == customGalleryRole.Id);
        preservedCustomRole.DefaultLandingTarget.Should().Be("menu:theme-gallery");
        preservedCustomRole.IsLandingEnforced.Should().BeTrue();
    }
}
