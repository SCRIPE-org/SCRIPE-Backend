using Core.Application.Abstractions.Seeding;
using CRM.Infrastructure.Providers;
using Xunit;

namespace CRM.Application.Tests;

public class CrmPermissionProviderTests
{
    private readonly CRMPermissionProvider _provider = new();

    [Fact]
    public void GetPermissions_ShouldReturnExpectedDefinitions()
    {
        // Act
        var permissions = _provider.GetPermissions();

        // Assert
        permissions.Should().HaveCount(50);
    }

    [Fact]
    public void GetPermissions_ShouldNotContainReadAllPermission()
    {
        // Act
        var permissions = _provider.GetPermissions();

        // Assert: Zero read_all permissions exist in CRM
        permissions
            .Should()
            .NotContain(p => p.Action == "read_all" || p.Resource == "crm.records.read_all");
        permissions.Should().NotContain(p => $"{p.Resource}.{p.Action}" == "crm.records.read_all");
    }

    [Fact]
    public void GetPermissions_ShouldContainAllFivePolymorphicBridgePermissions()
    {
        // Act
        var permissions = _provider.GetPermissions();
        var codes = permissions.Select(p => $"{p.Resource}.{p.Action}").ToHashSet();

        // Assert
        codes.Should().Contain("crm.leads.view");
        codes.Should().Contain("crm.accounts.view");
        codes.Should().Contain("crm.contacts.view");
        codes.Should().Contain("crm.contacts.update");
        codes.Should().Contain("crm.opportunities.view");
    }

    [Fact]
    public void GetPermissions_PlatformOnly_ShouldBeTrueOnlyForFulfillment()
    {
        // Act
        var permissions = _provider.GetPermissions();
        var platformOnly = permissions.Where(p => p.PlatformOnly).ToList();

        // Assert
        platformOnly.Should().ContainSingle();
        var p = platformOnly.Single();
        $"{p.Resource}.{p.Action}".Should().Be("provider.sales.fulfillment.request");
        p.DefaultRoles.Should().Contain("PLATFORM_COMMERCIAL_OPS");
    }

    [Fact]
    public void GetPermissions_ShouldContainAllCanonicalHttpActions()
    {
        // Act
        var permissions = _provider.GetPermissions();
        var codes = permissions.Select(p => $"{p.Resource}.{p.Action}").ToHashSet();

        // Overview operations
        codes.Should().Contain("crm.overview.read");

        // Lead operations
        codes.Should().Contain("crm.leads.read");
        codes.Should().Contain("crm.leads.create");
        codes.Should().Contain("crm.leads.update");
        codes.Should().Contain("crm.leads.qualify");

        // Account operations
        codes.Should().Contain("crm.accounts.read");
        codes.Should().Contain("crm.accounts.create");
        codes.Should().Contain("crm.accounts.update");

        // Contact operations
        codes.Should().Contain("crm.contacts.read");
        codes.Should().Contain("crm.contacts.create");

        // Opportunity operations
        codes.Should().Contain("crm.opportunities.read");
        codes.Should().Contain("crm.opportunities.create");
        codes.Should().Contain("crm.opportunities.update");
        codes.Should().Contain("crm.opportunities.stage");
        codes.Should().Contain("crm.opportunities.close");
        codes.Should().Contain("crm.opportunities.stage.override");
        codes.Should().Contain("crm.opportunities.reopen");

        // Administration & activity operations
        codes.Should().Contain("crm.records.assign");
        codes.Should().Contain("crm.activities.read");
        codes.Should().Contain("crm.activities.create");
        codes.Should().Contain("crm.activities.followup");
        codes.Should().Contain("crm.communications.send");
        codes.Should().Contain("crm.pipelines.read");
        codes.Should().Contain("crm.pipelines.manage");
        codes.Should().Contain("crm.settings.manage");
        codes.Should().Contain("crm.workflow_roles.manage");
        codes.Should().Contain("crm.leads.triage_unassigned");
        codes.Should().Contain("crm.grants.manage");
        codes.Should().Contain("crm.approvals.decide");
        codes.Should().Contain("crm.fulfillment.request");
        codes.Should().Contain("crm.pipelines.restricted.override");
        codes.Should().NotContain("crm.roles.manage_scoped");
        codes.Should().Contain("crm.reports.read");
        codes.Should().Contain("crm.reports.export");
    }
}
