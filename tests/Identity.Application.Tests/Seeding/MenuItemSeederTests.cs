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
}
