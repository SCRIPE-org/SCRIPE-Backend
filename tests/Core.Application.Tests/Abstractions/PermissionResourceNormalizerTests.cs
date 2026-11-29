using AstraFlow.Assertions;
using Core.Application.Abstractions;

namespace Core.Application.Tests.Abstractions;

/// <summary>
/// Unit tests verifying dotted-resource-safe normalization in <see cref="PermissionResourceNormalizer"/>.
/// </summary>
public sealed class PermissionResourceNormalizerTests
{
    [Theory]
    [InlineData("admins.view", "admins")]
    [InlineData("admins.assign_roles", "admins")]
    [InlineData("roles.clone", "roles")]
    [InlineData("crm.opportunities.view", "crm.opportunities")]
    [InlineData("crm.opportunities.export", "crm.opportunities")]
    [InlineData("crm.pipelines.stage.override", "crm.pipelines")]
    [InlineData("finance.payments.create", "finance.payments")]
    [InlineData("datatransfer.jobs.cancel", "datatransfer.jobs")]
    [InlineData("catalog-pricing.apply-discount-tax.execute", "catalog-pricing.apply-discount-tax")]
    [InlineData("system.security.configure", "system.security")]
    [InlineData("provider.sales.fulfillment.view", "provider.sales.fulfillment")]
    public void ExtractResource_PermissionCodes_PreservesMultiSegmentResources(
        string input,
        string expected
    )
    {
        PermissionResourceNormalizer.ExtractResource(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("admins", "admins")]
    [InlineData("crm.opportunities", "crm.opportunities")]
    [InlineData("crm.future_entity", "crm.future_entity")]
    [InlineData("finance.payments", "finance.payments")]
    [InlineData("datatransfer.jobs", "datatransfer.jobs")]
    [InlineData("system.security", "system.security")]
    [InlineData("CRM.Opportunities", "crm.opportunities")]
    public void ExtractResource_BareResources_AreNeverTruncated(
        string input,
        string expected
    )
    {
        PermissionResourceNormalizer.ExtractResource(input).Should().Be(expected);
    }

    [Fact]
    public void ExtractResource_CatalogOverridesFallbackHeuristic()
    {
        var codeToResource = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["custom.module.subfeature.custom_verb"] = "custom.module.subfeature",
        };
        var knownResources = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "custom.module.subfeature",
        };

        PermissionResourceNormalizer
            .ExtractResource("custom.module.subfeature.custom_verb", codeToResource, knownResources)
            .Should()
            .Be("custom.module.subfeature");

        PermissionResourceNormalizer
            .ExtractResource("custom.module.subfeature", codeToResource, knownResources)
            .Should()
            .Be("custom.module.subfeature");
    }

    [Fact]
    public void TryExtractSingleResource_ReturnsCommonResourceOrNullWhenMixed()
    {
        PermissionResourceNormalizer
            .TryExtractSingleResource(["crm.opportunities.view", "crm.opportunities.export"])
            .Should()
            .Be("crm.opportunities");

        PermissionResourceNormalizer
            .TryExtractSingleResource(["crm.opportunities.view", "crm.leads.view"])
            .Should()
            .BeNull();

        PermissionResourceNormalizer.TryExtractSingleResource([]).Should().BeNull();
    }
}
