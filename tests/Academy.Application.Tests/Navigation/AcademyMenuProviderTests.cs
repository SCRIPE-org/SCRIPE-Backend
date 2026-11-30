using Academy.Infrastructure.Providers;
using AstraFlow.Assertions;
using Core.Application.Abstractions.Seeding;

namespace Academy.Application.Tests.Navigation;

public class AcademyMenuProviderTests
{
    private readonly AcademyMenuProvider _provider = new();

    [Fact]
    public void Workspace_HasAcademyKeyAndFeatureFlag()
    {
        var workspace = _provider.Workspace;

        workspace.Key.Should().Be("academy");
        workspace.FeatureFlag.Should().Be("Academy.Enabled");
        workspace.HomeRoute.Should().Be("/academy");
        workspace.Type.Should().Be(WorkspaceType.Module);
        workspace.ContextScope.Should().Be(WorkspaceContextScope.TenantOnly);
        workspace.NameEn.Should().Be("Academy Operations");
        workspace.NameAr.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void GetMenuItems_ContainsOperationalGroupsAndChildren()
    {
        var menuItems = _provider.GetMenuItems();

        menuItems.Should().NotBeEmpty();
        var slugs = menuItems.Select(m => m.Slug).ToList();

        slugs.Should().Contain("academy-group-operations");
        slugs.Should().Contain("academy-group-lifecycle");
        slugs.Should().Contain("academy-group-delivery");
        slugs.Should().Contain("academy-group-settings");

        var allChildren = menuItems
            .SelectMany(m => m.Children ?? Array.Empty<MenuItemDefinition>())
            .ToList();
        var childSlugs = allChildren.Select(c => c.Slug).ToList();

        // 1. Operations Overview Group (DEF-007: Command Center, Seasons, Finance, Reports)
        var operationsGroup = menuItems.Single(m => m.Slug == "academy-group-operations");
        var operationsChildren = operationsGroup.Children!.Select(c => c.Slug).ToList();
        operationsChildren
            .Should()
            .Equal("academy-overview", "academy-seasons", "academy-finance", "academy-analytics");

        // 2. Athlete Lifecycle Group
        var lifecycleGroup = menuItems.Single(m => m.Slug == "academy-group-lifecycle");
        var lifecycleChildren = lifecycleGroup.Children!.Select(c => c.Slug).ToList();
        lifecycleChildren
            .Should()
            .Equal("academy-athletes", "academy-trials", "academy-enrollments");

        // 3. Training Delivery Group (DEF-007 + DEF-009: Programs, Offerings, Groups, Sessions, Attendance)
        var deliveryGroup = menuItems.Single(m => m.Slug == "academy-group-delivery");
        var deliveryChildren = deliveryGroup.Children!.Select(c => c.Slug).ToList();
        deliveryChildren
            .Should()
            .Equal(
                "academy-programs",
                "academy-offerings",
                "academy-groups",
                "academy-sessions",
                "academy-attendance"
            );

        // 4. Settings & Locations Group
        var settingsGroup = menuItems.Single(m => m.Slug == "academy-group-settings");
        var settingsChildren = settingsGroup.Children!.Select(c => c.Slug).ToList();
        settingsChildren.Should().Equal("academy-locations", "academy-sports");

        // Unreleased future features must NOT be present in navigation
        childSlugs.Should().NotContain("academy-assessments");
    }

    [Fact]
    public void GetMenuItems_VerifiesRoutesAndResourcesForS5ToS8()
    {
        var menuItems = _provider.GetMenuItems();
        var allChildren = menuItems
            .SelectMany(m => m.Children ?? Array.Empty<MenuItemDefinition>())
            .ToList();

        var offerings = allChildren.Single(c => c.Slug == "academy-offerings");
        offerings.Route.Should().Be("/academy/offerings");
        offerings.Resource.Should().Be("academy-offerings");

        var sessions = allChildren.Single(c => c.Slug == "academy-sessions");
        sessions.Route.Should().Be("/academy/sessions");
        sessions.Resource.Should().Be("academy-sessions");

        var attendance = allChildren.Single(c => c.Slug == "academy-attendance");
        attendance.Route.Should().Be("/academy/attendance");
        attendance.Resource.Should().Be("academy-attendance");

        var finance = allChildren.Single(c => c.Slug == "academy-finance");
        finance.Route.Should().Be("/academy/fees-receivables");
        finance.Resource.Should().Be("academy-enrollments");

        var analytics = allChildren.Single(c => c.Slug == "academy-analytics");
        analytics.Route.Should().Be("/academy/reports");
        analytics.Resource.Should().Be("academy-overview");
    }
}
