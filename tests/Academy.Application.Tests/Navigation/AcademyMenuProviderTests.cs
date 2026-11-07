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
        workspace.NameEn.Should().Be("Academy");
        workspace.NameAr.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void GetMenuItems_ContainsOperationalGroupsAndChildren()
    {
        var menuItems = _provider.GetMenuItems();

        menuItems.Should().NotBeEmpty();
        var slugs = menuItems.Select(m => m.Slug).ToList();

        slugs.Should().Contain("academy-group-operations");
        slugs.Should().Contain("academy-group-intake");
        slugs.Should().Contain("academy-group-delivery");
        slugs.Should().Contain("academy-group-settings");

        var allChildren = menuItems.SelectMany(m => m.Children ?? Array.Empty<MenuItemDefinition>()).ToList();
        var childSlugs = allChildren.Select(c => c.Slug).ToList();

        childSlugs.Should().Contain("academy-overview");
        childSlugs.Should().Contain("academy-athletes");
        childSlugs.Should().Contain("academy-trials");
        childSlugs.Should().Contain("academy-enrollments");
        childSlugs.Should().Contain("academy-programs");
        childSlugs.Should().Contain("academy-groups");
        childSlugs.Should().Contain("academy-locations");

        // Unreleased S5/S6 features must NOT be present in navigation
        childSlugs.Should().NotContain("academy-sessions");
        childSlugs.Should().NotContain("academy-attendance");
        childSlugs.Should().NotContain("academy-assessments");
    }
}
