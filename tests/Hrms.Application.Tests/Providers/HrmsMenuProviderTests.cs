using AstraFlow.Assertions;
using Core.Application.Abstractions.Seeding;
using Hrms.Infrastructure.Providers;

namespace Hrms.Application.Tests.Providers;

/// <summary>
/// Unit tests verifying <see cref="HrmsMenuProvider"/> canonical workspace routing and menu registration.
/// </summary>
public sealed class HrmsMenuProviderTests
{
    private readonly HrmsMenuProvider _sut = new();

    [Fact]
    public void Workspace_ResolvesCleanlyToCanonicalHrmsHomeRoute()
    {
        _sut.ModuleName.Should().Be("Hrms");
        _sut.Workspace.Key.Should().Be("hrms");
        _sut.Workspace.FeatureFlag.Should().Be("Hrms.Access");
        _sut.Workspace.HomeRoute.Should().Be("/hrms");
    }

    [Fact]
    public void GetMenuItems_IncludesBackingOverviewItemForHomeRoute()
    {
        var items = _sut.GetMenuItems();
        var group = items.Single(i => i.Slug == "hrms-group");
        var allItems = Flatten(items).ToList();

        group.FeatureFlag.Should().Be("Hrms.Enabled");
        allItems.Should().Contain(i => i.Route == "/hrms" && i.Slug == "hrms-overview");
    }

    private static IEnumerable<MenuItemDefinition> Flatten(IEnumerable<MenuItemDefinition> items)
    {
        foreach (var item in items)
        {
            yield return item;
            if (item.Children is not null)
            {
                foreach (var child in Flatten(item.Children))
                {
                    yield return child;
                }
            }
        }
    }
}
