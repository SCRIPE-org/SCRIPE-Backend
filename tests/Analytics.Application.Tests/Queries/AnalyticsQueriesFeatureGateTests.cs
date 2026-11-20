using Analytics.Application.Queries;
using AstraFlow.Assertions;
using Core.Application.Abstractions;

namespace Analytics.Application.Tests.Queries;

/// <summary>
/// Regression coverage for the Analytics forensic audit's feature-gating gap:
/// Analytics.Access/Analytics.Enabled were previously enforced only as UI-nav
/// visibility (AnalyticsMenuProvider), never in the request pipeline -- a tenant
/// without the feature enabled but holding the raw "analytics-events.view"
/// permission could still call these queries directly. Both queries must now
/// opt into FeatureCheckBehavior via IRequireFeature, the same mechanism every
/// other feature-gated query/command in the codebase uses.
/// </summary>
public sealed class AnalyticsQueriesFeatureGateTests
{
    [Fact]
    public void GetAnalyticsEventsQuery_RequiresAnalyticsEnabledFeature()
    {
        var query = new GetAnalyticsEventsQuery();

        query.Should().BeAssignableTo<IRequireFeature>();
        ((IRequireFeature)query).RequiredFeatureName.Should().Be("Analytics.Enabled");
    }

    [Fact]
    public void GetDailyMetricsQuery_RequiresAnalyticsEnabledFeature()
    {
        var query = new GetDailyMetricsQuery(
            "booking.created",
            DateTime.UtcNow.Date,
            DateTime.UtcNow.Date
        );

        query.Should().BeAssignableTo<IRequireFeature>();
        ((IRequireFeature)query).RequiredFeatureName.Should().Be("Analytics.Enabled");
    }
}
