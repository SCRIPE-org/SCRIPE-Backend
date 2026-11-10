using Academy.Infrastructure.Providers;
using Core.Application.Abstractions.Seeding;
using AwesomeAssertions;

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

        var allChildren = menuItems.SelectMany(m => m.Children ?? Array.Empty<MenuItemDefinition>()).ToList();
        var childSlugs = allChildren.Select(c => c.Slug).ToList();

        // 1. Operations Overview Group
        childSlugs.Should().Contain("academy-overview");
        childSlugs.Should().Contain("academy-seasons");
        childSlugs.Should().Contain("academy-sessions");
        childSlugs.Should().Contain("academy-attendance");
        childSlugs.Should().Contain("academy-finance");
        childSlugs.Should().Contain("academy-analytics");

        // 2. Athlete Lifecycle Group
        childSlugs.Should().Contain("academy-athletes");
        childSlugs.Should().Contain("academy-trials");
        childSlugs.Should().Contain("academy-enrollments");

        // 3. Training Delivery Group
        childSlugs.Should().Contain("academy-programs");
        childSlugs.Should().Contain("academy-groups");

        // 4. Settings & Locations Group
        childSlugs.Should().Contain("academy-locations");
        childSlugs.Should().Contain("academy-sports");

        // Unreleased future features must NOT be present in navigation
        childSlugs.Should().NotContain("academy-assessments");
    }

    [Fact]
    public void GetMenuItems_VerifiesRoutesAndResourcesForS5ToS8()
    {
        var menuItems = _provider.GetMenuItems();
        var allChildren = menuItems.SelectMany(m => m.Children ?? Array.Empty<MenuItemDefinition>()).ToList();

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
