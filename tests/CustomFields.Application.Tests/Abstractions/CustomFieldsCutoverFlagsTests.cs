using AstraFlow.Assertions;
using CustomFields.Application.Abstractions;
using CustomFields.Infrastructure.Providers;

namespace CustomFields.Application.Tests.Abstractions;

public sealed class CustomFieldsCutoverFlagsTests
{
    [Fact]
    public void FlagNameFor_ShouldComposeExpectedName()
    {
        CustomFieldsCutoverFlags
            .FlagNameFor("communication.message-template")
            .Should()
            .Be("CustomFields.Cutover.communication.message-template");
    }

    /// <summary>
    /// Step 1.4 final-review Fix 8: FeatureDefinition's own compiler default for
    /// DefaultValue is "true" (see FeatureDefinition.cs) -- a future cutover flag
    /// registration with an accidentally-shifted or omitted positional argument
    /// would silently ship default-on for every tenant with no explicit override,
    /// the exact opposite of every safety rationale documented on
    /// CustomFieldsCutoverOptions/CustomFieldsCutoverFlags. Every registered
    /// CustomFields.Cutover.* flag must explicitly default to "false".
    /// </summary>
    [Fact]
    public void GetFeatures_ShouldDefaultEveryCutoverFlagToFalse()
    {
        var cutoverFlags = new CustomFieldsFeatureProvider()
            .GetFeatures()
            .Where(f => f.Key.StartsWith("CustomFields.Cutover.", StringComparison.Ordinal))
            .ToList();

        cutoverFlags.Should().NotBeEmpty();
        cutoverFlags.Should().OnlyContain(f => f.DefaultValue == "false");
    }
}
