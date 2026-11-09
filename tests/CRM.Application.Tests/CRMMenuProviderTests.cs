using AwesomeAssertions;
using Core.Application.Abstractions.Seeding;
using CRM.Infrastructure.Providers;
using Xunit;

namespace CRM.Application.Tests;

public sealed class CRMMenuProviderTests
{
    private readonly CRMMenuProvider _sut = new();

    [Fact]
    public void ModuleName_ShouldBeCRM()
    {
        _sut.ModuleName.Should().Be("CRM");
    }

    [Fact]
    public void Workspace_ShouldBeConfiguredProperly()
    {
        var ws = _sut.Workspace;

        ws.Key.Should().Be("crm");
        ws.NameEn.Should().Be("CRM");
        ws.NameAr.Should().Be("إدارة علاقات العملاء");
        ws.Icon.Should().Be("LayoutGrid");
        ws.SortOrder.Should().Be(10);
        ws.ColorHue.Should().Be(249);
        ws.ColorChroma.Should().Be(0.18);
        ws.Type.Should().Be(WorkspaceType.Module);
        ws.ContextScope.Should().Be(WorkspaceContextScope.TenantOnly);
        ws.FeatureFlag.Should().Be("CRM.Enabled");
        ws.HomeRoute.Should().Be("/crm");
        ws.RequiredPermission.Should().BeNull();
    }

    [Fact]
    public void GetMenuItems_ShouldContainCrmGroupWithNineChildren()
    {
        var groups = _sut.GetMenuItems();

        groups.Should().HaveCount(1);
        var group = groups.Single();
        group.Slug.Should().Be("crm-group");
        group.NameEn.Should().Be("CRM Operations");
        group.Children.Should().HaveCount(9);
    }

    [Fact]
    public void GetMenuItems_Overview_ShouldHaveCanonicalReadPermission()
    {
        var items = _sut.GetMenuItems().SelectMany(g => g.Children!).ToList();
        var overview = items.Single(i => i.Slug == "crm-overview");

        overview.Route.Should().Be("/crm");
        overview.Icon.Should().Be("LayoutDashboard");
        overview.SortOrder.Should().Be(1);
        overview.Resource.Should().Be("crm.overview.read");
    }

    [Fact]
    public void GetMenuItems_ChildItems_ShouldMapStrictlyToHttpReadPermissions()
    {
        var items = _sut.GetMenuItems().SelectMany(g => g.Children!).ToList();

        var leads = items.Single(i => i.Slug == "crm-leads");
        leads.Route.Should().Be("/crm/leads");
        leads.Resource.Should().Be("crm.leads.read");

        var opportunities = items.Single(i => i.Slug == "crm-opportunities");
        opportunities.Route.Should().Be("/crm/opportunities");
        opportunities.Resource.Should().Be("crm.opportunities.read");

        var accounts = items.Single(i => i.Slug == "crm-accounts");
        accounts.Route.Should().Be("/crm/accounts");
        accounts.Resource.Should().Be("crm.accounts.read");

        var contacts = items.Single(i => i.Slug == "crm-contacts");
        contacts.Route.Should().Be("/crm/contacts");
        contacts.Resource.Should().Be("crm.contacts.read");

        var activities = items.Single(i => i.Slug == "crm-activities");
        activities.Route.Should().Be("/crm/activities");
        activities.Resource.Should().Be("crm.activities.read");

        var pipelines = items.Single(i => i.Slug == "crm-pipelines");
        pipelines.Route.Should().Be("/crm/pipelines");
        pipelines.Resource.Should().Be("crm.pipelines.read");

        var reports = items.Single(i => i.Slug == "crm-reports");
        reports.Route.Should().Be("/crm/reports");
        reports.Resource.Should().Be("crm.reports.read");

        var settings = items.Single(i => i.Slug == "crm-settings");
        settings.Route.Should().Be("/crm/settings");
        settings.Resource.Should().Be("crm.settings.manage");
    }

    [Fact]
    public void GetMenuItems_ShouldNotContainPolymorphicBridgeViewPermissions()
    {
        var items = _sut.GetMenuItems().SelectMany(g => g.Children!).ToList();

        foreach (var item in items)
        {
            item.Resource.Should().NotBeNullOrWhiteSpace();
            item.Resource.Should()
                .NotEndWith(
                    ".view",
                    "menu items must map to HTTP route .read actions, never polymorphic bridge .view actions"
                );
        }
    }
}
