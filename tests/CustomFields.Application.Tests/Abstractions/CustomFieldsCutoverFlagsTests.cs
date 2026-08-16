using CustomFields.Application.Abstractions;
using FluentAssertions;

namespace CustomFields.Application.Tests.Abstractions;

public sealed class CustomFieldsCutoverFlagsTests
{
    [Fact]
    public void FlagNameFor_ShouldComposeExpectedName()
    {
        CustomFieldsCutoverFlags.FlagNameFor("communication.message-template")
            .Should().Be("CustomFields.Cutover.communication.message-template");
    }
}
