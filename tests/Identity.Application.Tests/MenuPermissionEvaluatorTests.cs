using AstraFlow.Assertions;
using Identity.Application.Queries.Menu;

namespace Identity.Application.Tests;

public sealed class MenuPermissionEvaluatorTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void HasResourceViewPermission_ShouldReturnTrue_WhenResourceIsNullOrWhitespace(
        string? resource
    )
    {
        var permissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var result = MenuPermissionEvaluator.HasResourceViewPermission(resource, permissions);

        result.Should().BeTrue();
    }

    [Fact]
    public void HasResourceViewPermission_ShouldReturnFalse_WhenPermissionsIsEmpty_AndResourceIsSpecified()
    {
        var permissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var result = MenuPermissionEvaluator.HasResourceViewPermission("tenants", permissions);

        result.Should().BeFalse();
    }

    [Fact]
    public void HasResourceViewPermission_ShouldRequireTenantsView_ForCoarseTenantsResource()
    {
        var permissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "tenants.view" };

        var result = MenuPermissionEvaluator.HasResourceViewPermission("tenants", permissions);

        result.Should().BeTrue();
    }

    [Theory]
    [InlineData("tenants.view_self")]
    [InlineData("tenants.view_details")]
    public void HasResourceViewPermission_ShouldDecoupleGranularPermissions_AndDenyCoarseTenantsView(
        string granularPerm
    )
    {
        // Regression test: Previously, MenuPermissionEvaluator aliased view_self and view_details
        // into coarse resource.view, which caused restricted users to be granted access to the
        // privileged platform tenants management route (/tenants).
        var permissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { granularPerm };

        var result = MenuPermissionEvaluator.HasResourceViewPermission("tenants", permissions);

        result.Should().BeFalse();
    }

    [Fact]
    public void HasResourceViewPermission_ShouldAllow_WhenExactExplicitDottedPermissionMatches()
    {
        var permissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "tenants.view_self",
        };

        var result = MenuPermissionEvaluator.HasResourceViewPermission(
            "tenants.view_self",
            permissions
        );

        result.Should().BeTrue();
    }

    [Fact]
    public void HasResourceViewPermission_ShouldSupportAlternativeSyntax_WhenAnyAlternativeMatches()
    {
        var permissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "tenants.view_self",
        };

        var result = MenuPermissionEvaluator.HasResourceViewPermission(
            "tenants.view|tenants.view_self",
            permissions
        );

        result.Should().BeTrue();
    }

    [Fact]
    public void HasResourceViewPermission_ShouldSupportAlternativeSyntax_WhenNeitherAlternativeMatches()
    {
        var permissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "customer-accounts.view",
        };

        var result = MenuPermissionEvaluator.HasResourceViewPermission(
            "tenants.view|tenants.view_self",
            permissions
        );

        result.Should().BeFalse();
    }

    [Fact]
    public void HasResourceViewPermission_ShouldSupportConjunctionSyntax_WhenAllTokensMatch()
    {
        var permissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "tenants.view",
            "tenants.audit",
        };

        var result = MenuPermissionEvaluator.HasResourceViewPermission(
            "tenants.view&tenants.audit",
            permissions
        );

        result.Should().BeTrue();
    }

    [Fact]
    public void HasResourceViewPermission_ShouldSupportConjunctionSyntax_WhenOneTokenMissing()
    {
        var permissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "tenants.view" };

        var result = MenuPermissionEvaluator.HasResourceViewPermission(
            "tenants.view&tenants.audit",
            permissions
        );

        result.Should().BeFalse();
    }

    [Fact]
    public void HasResourceViewPermission_ShouldSupportCompoundAlternativeAndConjunction()
    {
        var permissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "tenants.view",
            "tenants.manage",
        };

        // Alternative 1: tenants.view_self (fails)
        // Alternative 2: tenants.view & tenants.manage (succeeds)
        var result = MenuPermissionEvaluator.HasResourceViewPermission(
            "tenants.view_self | tenants.view & tenants.manage",
            permissions
        );

        result.Should().BeTrue();
    }

    [Fact]
    public void HasResourceViewPermission_ShouldSupportDottedResource_WithViewSuffixFallback()
    {
        var permissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "crm.leads.view",
        };

        var result = MenuPermissionEvaluator.HasResourceViewPermission("crm.leads", permissions);

        result.Should().BeTrue();
    }

    [Fact]
    public void HasResourceViewPermission_ShouldSupportDottedResource_WithReadSuffixFallback()
    {
        var permissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "crm.activities.read",
        };

        var result = MenuPermissionEvaluator.HasResourceViewPermission(
            "crm.activities",
            permissions
        );

        result.Should().BeTrue();
    }
}
