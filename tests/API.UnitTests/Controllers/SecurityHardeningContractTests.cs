using System.Reflection;
using Analytics.Infrastructure.Providers;
using API.Controllers;
using API.Controllers.Marketplace;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Authorization;
using global::Identity.Application.Queries.Dashboard;
using global::Identity.Infrastructure.Persistence.Seeding;
using Marketplace.Application.Queries;
using Marketplace.Infrastructure.Providers;
using Microsoft.AspNetCore.Mvc;
using Venue.Infrastructure.Providers;
using Xunit;

namespace API.UnitTests.Controllers;

public sealed class SecurityHardeningContractTests
{
    [Fact]
    public void CustomizationSystemSettings_ShouldRequireDedicatedPlatformPermissions()
    {
        var getAttr = typeof(CustomizationController)
            .GetMethod(nameof(CustomizationController.GetSystemSettings))!
            .GetCustomAttribute<PermissionRequiredAttribute>();
        var putAttr = typeof(CustomizationController)
            .GetMethod(nameof(CustomizationController.UpdateSystemSettings))!
            .GetCustomAttribute<PermissionRequiredAttribute>();

        getAttr.Should().NotBeNull();
        getAttr!.Permission.Should().Be("system_settings.view");

        putAttr.Should().NotBeNull();
        putAttr!.Permission.Should().Be("system_settings.update");
    }

    [Fact]
    public void DashboardController_GetSubscriptionDashboard_VaryByHeaderIncludesTenantContext()
    {
        var cacheAttr = typeof(DashboardController)
            .GetMethod(nameof(DashboardController.GetSubscriptionDashboard))!
            .GetCustomAttribute<ResponseCacheAttribute>();

        cacheAttr.Should().NotBeNull();
        cacheAttr!.VaryByHeader.Should().Contain("Authorization");
        cacheAttr.VaryByHeader.Should().Contain("X-Tenant-Context");
    }

    [Fact]
    public void DashboardQueries_ShouldImplementRequiredFeatureGates()
    {
        ((IRequireFeature)new GetDashboardSummaryQuery())
            .RequiredFeatureName.Should()
            .Be("Identity.Dashboard.Enabled");
        ((IRequireFeature)new GetEventTypeDistributionQuery())
            .RequiredFeatureName.Should()
            .Be("Identity.Dashboard.Enabled");
        ((IRequireFeature)new GetExpiringRolesQuery())
            .RequiredFeatureName.Should()
            .Be("Identity.Dashboard.Enabled");
        ((IRequireFeature)new GetLoginActivityQuery())
            .RequiredFeatureName.Should()
            .Be("Identity.Dashboard.Enabled");
        ((IRequireFeature)new GetRecentChangesQuery())
            .RequiredFeatureName.Should()
            .Be("Identity.Dashboard.Enabled");
        ((IRequireFeature)new GetSecurityEventsQuery())
            .RequiredFeatureName.Should()
            .Be("Identity.SecurityPage.Enabled");
        ((IRequireFeature)new GetTopBlockedIPsQuery())
            .RequiredFeatureName.Should()
            .Be("Identity.SecurityPage.Enabled");
    }

    [Fact]
    public void AppFinancialsController_ShouldHaveAdminOnly_AndQueriesShouldRequireMarketplaceFeature()
    {
        typeof(AppFinancialsController)
            .GetCustomAttribute<AdminOnlyAttribute>()
            .Should()
            .NotBeNull();
        ((IRequireFeature)new GetAppPurchasesQuery(1, 20, null))
            .RequiredFeatureName.Should()
            .Be("Marketplace.Enabled");
        ((IRequireFeature)new GetDeveloperPayoutsQuery(Guid.NewGuid(), 1, 20))
            .RequiredFeatureName.Should()
            .Be("Marketplace.Enabled");
        ((IRequireFeature)new GetMarketplaceCommissionSettingsQuery())
            .RequiredFeatureName.Should()
            .Be("Marketplace.Enabled");
    }

    [Fact]
    public void MarketplacePermissionProvider_ShouldMarkPlatformFinancialPermissionsPlatformOnly()
    {
        var permissions = new MarketplacePermissionProvider().GetPermissions();
        permissions
            .Single(p => p.Resource == "developerpayouts" && p.Action == "process")
            .PlatformOnly.Should()
            .BeTrue();
        permissions
            .Single(p => p.Resource == "marketplacesettings" && p.Action == "manage")
            .PlatformOnly.Should()
            .BeTrue();
    }

    [Fact]
    public void MenuProviders_ShouldAlignResourcesAndCrossModuleFeatureFlags()
    {
        var identityItems = new IdentityMenuProvider()
            .GetMenuItems()
            .SelectMany(g =>
                ((IEnumerable<MenuItemDefinition>)new[] { g }).Concat(
                    (g.Children as IEnumerable<MenuItemDefinition>)
                        ?? Enumerable.Empty<MenuItemDefinition>()
                )
            )
            .ToList();
        identityItems.Single(i => i.Slug == "overview").Resource.Should().Be("dashboard.view");

        var analyticsItems = new AnalyticsMenuProvider()
            .GetMenuItems()
            .SelectMany(g =>
                ((IEnumerable<MenuItemDefinition>)new[] { g }).Concat(
                    (g.Children as IEnumerable<MenuItemDefinition>)
                        ?? Enumerable.Empty<MenuItemDefinition>()
                )
            )
            .ToList();
        analyticsItems
            .Single(i => i.Slug == "analytics-group")
            .FeatureFlag.Should()
            .Be("Analytics.Enabled");
        analyticsItems
            .Single(i => i.Slug == "analytics-events")
            .FeatureFlag.Should()
            .Be("Analytics.Enabled");

        var venueItems = new VenueMenuProvider()
            .GetMenuItems()
            .SelectMany(g =>
                ((IEnumerable<MenuItemDefinition>)new[] { g }).Concat(
                    (g.Children as IEnumerable<MenuItemDefinition>)
                        ?? Enumerable.Empty<MenuItemDefinition>()
                )
            )
            .ToList();
        venueItems.Single(i => i.Slug == "venue-money").FeatureFlag.Should().Be("Finance.Enabled");
        venueItems
            .Single(i => i.Slug == "venue-receivables")
            .FeatureFlag.Should()
            .Be("Finance.Enabled");
        venueItems
            .Single(i => i.Slug == "venue-payments")
            .FeatureFlag.Should()
            .Be("Finance.Enabled");
        venueItems
            .Single(i => i.Slug == "venue-pricing")
            .FeatureFlag.Should()
            .Be("CatalogPricing.Enabled");
    }
}
