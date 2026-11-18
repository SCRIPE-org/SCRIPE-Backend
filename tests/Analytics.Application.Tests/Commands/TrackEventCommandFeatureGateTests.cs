using Analytics.Application.Commands.Events;
using AstraFlow.Assertions;
using Core.Application.Abstractions;

namespace Analytics.Application.Tests.Commands;

public sealed class TrackEventCommandFeatureGateTests
{
    [Fact]
    public void TrackEventCommand_RequiresAnalyticsEnabledFeature()
    {
        var command = new TrackEventCommand("booking.created", null, null, null);

        command.Should().BeAssignableTo<IRequireFeature>();
        ((IRequireFeature)command).RequiredFeatureName.Should().Be("Analytics.Enabled");
    }
}
