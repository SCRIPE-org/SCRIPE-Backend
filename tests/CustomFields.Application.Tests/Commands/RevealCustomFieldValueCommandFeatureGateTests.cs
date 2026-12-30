using AstraFlow.Assertions;
using Core.Application.Abstractions;
using CustomFields.Application.Commands;

namespace CustomFields.Application.Tests.Commands;

public sealed class RevealCustomFieldValueCommandFeatureGateTests
{
    [Fact]
    public void RevealSensitiveValue_RequiresCustomFieldsEnabledFeature()
    {
        var command = new RevealCustomFieldValueCommand("contact", "opaque-owner-id", "tax-id");

        command.Should().BeAssignableTo<IRequireFeature>();
        ((IRequireFeature)command).RequiredFeatureName.Should().Be("CustomFields.Enabled");
    }
}
