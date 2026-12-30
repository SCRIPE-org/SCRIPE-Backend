using System.Reflection;
using Analytics.Infrastructure.Providers;
using API.Controllers;
using API.Controllers.DataTransfer;
using API.Controllers.Marketplace;
using API.Filters;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Authorization;
using global::Identity.Application.Queries.Dashboard;
using global::Identity.Infrastructure.Persistence.Seeding;
using Marketplace.Application.Queries;
using Marketplace.Infrastructure.Providers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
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
    public void DashboardController_GetSubscriptionDashboard_ShouldDisableResponseCaching()
    {
        var cacheAttr = typeof(DashboardController)
            .GetMethod(nameof(DashboardController.GetSubscriptionDashboard))!
            .GetCustomAttribute<ResponseCacheAttribute>();

        cacheAttr.Should().NotBeNull();
        cacheAttr!.NoStore.Should().BeTrue();
        cacheAttr.Location.Should().Be(ResponseCacheLocation.None);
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
    public void AppFinancialsController_ShouldHaveOperationalUserOnly_AndQueriesShouldRequireMarketplaceFeature()
    {
        typeof(AppFinancialsController)
            .GetCustomAttribute<OperationalUserOnlyAttribute>()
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
        permissions
            .Single(p => p.Resource == "developerprofiles" && p.Action == "verify")
            .PlatformOnly.Should()
            .BeTrue();
        permissions
            .Single(p => p.Resource == "appsubmissions" && p.Action == "update")
            .PlatformOnly.Should()
            .BeTrue();

        AssertPlatformPolicy(
            typeof(DeveloperProfileController),
            nameof(DeveloperProfileController.Verify)
        );
        AssertPlatformPolicy(
            typeof(AppSubmissionController),
            nameof(AppSubmissionController.Approve)
        );
        AssertPlatformPolicy(
            typeof(AppSubmissionController),
            nameof(AppSubmissionController.Reject)
        );
        AssertPlatformPolicy(
            typeof(AppSubmissionController),
            nameof(AppSubmissionController.RequestRevisions)
        );
        AssertPlatformPolicy(typeof(AppCategoryController), nameof(AppCategoryController.Create));
        AssertPlatformPolicy(typeof(AppCategoryController), nameof(AppCategoryController.Update));
        AssertPlatformPolicy(typeof(AppCategoryController), nameof(AppCategoryController.Delete));
    }

    private static void AssertPlatformPolicy(Type controllerType, string actionName)
    {
        var method = controllerType.GetMethod(actionName);
        method.Should().NotBeNull();
        method!
            .GetCustomAttributes<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>(
                inherit: true
            )
            .Any(a => a.Policy == "PlatformUserPolicy")
            .Should()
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

    [Fact]
    public void EndpointResourceResolver_ShouldPreferActionResourceOverClassResource_AndDerivePermissionResources()
    {
        var actionOverridesClass = new DefaultHttpContext();
        actionOverridesClass.SetEndpoint(
            new Endpoint(
                null,
                new EndpointMetadataCollection(
                    new ResourceAttribute("finance.payments"),
                    new ResourceAttribute("finance.refunds"),
                    new PermissionRequiredAttribute("finance.refunds.approve")
                ),
                "RecordedPayments.Refund"
            )
        );

        EndpointResourceResolver.Resolve(actionOverridesClass).Should().Be("finance.refunds");
        EndpointResourceResolver
            .ResolveAll(actionOverridesClass)
            .Should()
            .BeEquivalentTo(["finance.refunds"]);

        var permissionDerived = new DefaultHttpContext();
        permissionDerived.SetEndpoint(
            new Endpoint(
                null,
                new EndpointMetadataCollection(
                    new PermissionRequiredAttribute("finance.receivables.view")
                ),
                "CustomerInvoices.Get"
            )
        );

        EndpointResourceResolver.Resolve(permissionDerived).Should().Be("finance.receivables");

        var multiPermissionWithMethodResource = new DefaultHttpContext();
        multiPermissionWithMethodResource.SetEndpoint(
            new Endpoint(
                null,
                new EndpointMetadataCollection(
                    new ResourceAttribute("contacts"),
                    new ResourceAttribute("organization-profiles"),
                    new PermissionRequiredAttribute("contacts.create"),
                    new PermissionRequiredAttribute("organization-profiles.create")
                ),
                "Contacts.CreateOrganization"
            )
        );

        EndpointResourceResolver
            .Resolve(multiPermissionWithMethodResource)
            .Should()
            .Be("organization-profiles");
        EndpointResourceResolver
            .ResolveAll(multiPermissionWithMethodResource)
            .Should()
            .BeEquivalentTo(["organization-profiles", "contacts"]);
    }

    [Fact]
    public void EndpointResourceResolver_ShouldFallbackToControllerOrPath_WithoutRequestServices()
    {
        var routeContext = new DefaultHttpContext();
        var routeData = new RouteData();
        routeData.Values["controller"] = "Branches";

        EndpointResourceResolver.Resolve(routeContext, routeData).Should().Be("branches");

        var pathContext = new DefaultHttpContext();
        pathContext.Request.Path = "/api/v1/CustomFields/export";

        EndpointResourceResolver.Resolve(pathContext).Should().Be("customfields");
    }

    [Fact]
    public void NonCrmControllersAndBackfillEndpoints_ShouldDeclareExplicitResourceAndOperationalUserOnlyGates()
    {
        typeof(BranchesController)
            .GetCustomAttribute<ResourceAttribute>()
            ?.ResourceName.Should()
            .Be("branches");
        typeof(BranchesController)
            .GetMethod(nameof(BranchesController.BackfillSearchIndex))!
            .GetCustomAttribute<OperationalUserOnlyAttribute>()
            .Should()
            .NotBeNull();

        typeof(global::API.Controllers.Contacts.ContactsController)
            .GetCustomAttribute<ResourceAttribute>()
            ?.ResourceName.Should()
            .Be("contacts");
        typeof(global::API.Controllers.Contacts.ContactsController)
            .GetMethod(
                nameof(global::API.Controllers.Contacts.ContactsController.BackfillSearchIndex)
            )!
            .GetCustomAttribute<OperationalUserOnlyAttribute>()
            .Should()
            .NotBeNull();
        typeof(global::API.Controllers.Contacts.ContactsController)
            .GetMethod(
                nameof(global::API.Controllers.Contacts.ContactsController.CreateOrganization)
            )!
            .GetCustomAttribute<ResourceAttribute>()
            ?.ResourceName.Should()
            .Be("organization-profiles");
        typeof(global::API.Controllers.Contacts.ContactsController)
            .GetMethod(nameof(global::API.Controllers.Contacts.ContactsController.CreatePerson))!
            .GetCustomAttribute<ResourceAttribute>()
            ?.ResourceName.Should()
            .Be("person-profiles");

        typeof(CustomFieldsController)
            .GetCustomAttribute<ResourceAttribute>()
            ?.ResourceName.Should()
            .Be("custom-fields");

        typeof(DataTransferController)
            .GetCustomAttribute<ResourceAttribute>()
            ?.ResourceName.Should()
            .Be("datatransfer.jobs");
        typeof(DataTransferController)
            .GetMethod(nameof(DataTransferController.DeletePreset))!
            .GetCustomAttribute<ResourceAttribute>()
            ?.ResourceName.Should()
            .Be("datatransfer.presets");

        typeof(RecordedPaymentsController)
            .GetCustomAttribute<ResourceAttribute>()
            ?.ResourceName.Should()
            .Be("finance.payments");
        typeof(RecordedPaymentsController)
            .GetMethod(nameof(RecordedPaymentsController.AllocatePayment))!
            .GetCustomAttribute<ResourceAttribute>()
            ?.ResourceName.Should()
            .Be("finance.payment-allocations");
        typeof(RecordedPaymentsController)
            .GetMethod(nameof(RecordedPaymentsController.IssueReceipt))!
            .GetCustomAttribute<ResourceAttribute>()
            ?.ResourceName.Should()
            .Be("finance.receipts");
        typeof(RecordedPaymentsController)
            .GetMethod(nameof(RecordedPaymentsController.RefundPayment))!
            .GetCustomAttribute<ResourceAttribute>()
            ?.ResourceName.Should()
            .Be("finance.refunds");
    }
}
