using AstraFlow.Assertions;
using CRM.Infrastructure.Providers;
using Xunit;

namespace CRM.Application.Tests;

public sealed class CrmFeatureProviderTests
{
    private readonly CRMFeatureProvider _provider = new();

    [Fact]
    public void ModuleName_ShouldBeCRM()
    {
        _provider.ModuleName.Should().Be("CRM");
    }

    [Fact]
    public void GetFeatures_ShouldReturnAllExpectedFeatureAndQuotaDefinitions()
    {
        var features = _provider.GetFeatures();

        features.Should().NotBeNull();
        features.Count.Should().Be(8);

        // Capability Gates
        features.Should().Contain(f => f.Key == "CRM.Enabled" && f.ValueType == "Boolean");
        features.Should().Contain(f => f.Key == "CRM.Pipelines.Custom" && f.ValueType == "Boolean");
        features
            .Should()
            .Contain(f => f.Key == "CRM.ManagerGrants.Enabled" && f.ValueType == "Boolean");
        features
            .Should()
            .Contain(f => f.Key == "CRM.Activities.Enabled" && f.ValueType == "Boolean");
        features.Should().Contain(f => f.Key == "CRM.DataImport" && f.ValueType == "Boolean");

        // Quotas
        features.Should().Contain(f => f.Key == "CRM.MaxPipelines" && f.ValueType == "Numeric");
        features.Should().Contain(f => f.Key == "CRM.MaxLeads" && f.ValueType == "Numeric");
        features.Should().Contain(f => f.Key == "CRM.MaxOpportunities" && f.ValueType == "Numeric");
    }
}
