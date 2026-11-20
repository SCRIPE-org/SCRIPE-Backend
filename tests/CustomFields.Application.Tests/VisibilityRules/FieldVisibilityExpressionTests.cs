using AstraFlow.Assertions;
using CustomFields.Application.VisibilityRules;

namespace CustomFields.Application.Tests.VisibilityRules;

/// <summary>
/// Parser tests for the row 5.3 <c>Context</c> rule payload.
///
/// Every rejection below is rejected at PARSE time on purpose. The alternative is discovering it at
/// evaluation time, where the only available response is to hide the field for a reason the
/// administrator cannot see — see FieldVisibilityEvaluator's malformed-rule policy.
/// </summary>
public sealed class FieldVisibilityExpressionTests
{
    private const string ValidEquals =
        """{"version":1,"visibleWhen":{"fieldKey":"status","operator":"equals","value":"terminated"}}""";

    [Fact]
    public void TryParse_ShouldSucceed_ForTheCanonicalShape()
    {
        var ok = FieldVisibilityExpression.TryParse(
            ValidEquals,
            out var expression,
            out var reason
        );

        ok.Should().BeTrue(because: reason);
        expression!.Version.Should().Be(1);
        expression.VisibleWhen.FieldKey.Should().Be("status");
        expression.VisibleWhen.Operator.Should().Be(FieldVisibilityOperator.Equals);
        expression.VisibleWhen.Value!.Value.GetString().Should().Be("terminated");
    }

    [Fact]
    public void TryParse_ShouldReturnAValueThatSurvivesTheCall()
    {
        // Pins the OBSERVABLE contract: the comparand is readable after TryParse returns, under GC
        // pressure, so a caller may hold the parsed expression across await points and cache it.
        //
        // WHAT THIS TEST DOES NOT DO, stated because the first version of it claimed otherwise:
        // it does NOT prove TryParse's defensive Clone() is necessary. Deleting that Clone() leaves
        // this test green -- verified by mutation -- because JsonSerializer.Deserialize into a
        // `JsonElement` property already yields a standalone element. That mutation is INERT, not a
        // surviving one, and the Clone() is documented as redundant at its own call site.
        FieldVisibilityExpression
            .TryParse(ValidEquals, out var expression, out _)
            .Should()
            .BeTrue();

        GC.Collect();
        GC.WaitForPendingFinalizers();
        _ = new string('x', 1_000_000);

        expression!.VisibleWhen.Value!.Value.GetString().Should().Be("terminated");
    }

    [Theory]
    [InlineData("equals", FieldVisibilityOperator.Equals)]
    [InlineData("notEquals", FieldVisibilityOperator.NotEquals)]
    [InlineData("in", FieldVisibilityOperator.In)]
    [InlineData("notIn", FieldVisibilityOperator.NotIn)]
    [InlineData("greaterThan", FieldVisibilityOperator.GreaterThan)]
    [InlineData("lessThan", FieldVisibilityOperator.LessThan)]
    [InlineData("isEmpty", FieldVisibilityOperator.IsEmpty)]
    [InlineData("isNotEmpty", FieldVisibilityOperator.IsNotEmpty)]
    public void TryParse_ShouldAcceptEveryOperatorInTheWireVocabulary(
        string wire,
        FieldVisibilityOperator expected
    )
    {
        // Arity-correct payload per operator, so this test measures operator mapping only.
        var value = wire switch
        {
            "isEmpty" or "isNotEmpty" => "",
            "in" or "notIn" => ",\"value\":[\"a\"]",
            "greaterThan" or "lessThan" => ",\"value\":10",
            _ => ",\"value\":\"x\"",
        };
        var json =
            $"{{\"version\":1,\"visibleWhen\":{{\"fieldKey\":\"f\",\"operator\":\"{wire}\"{value}}}}}";

        FieldVisibilityExpression
            .TryParse(json, out var expression, out var reason)
            .Should()
            .BeTrue(because: reason);
        expression!.VisibleWhen.Operator.Should().Be(expected);
    }

    [Theory]
    [InlineData("EQUALS")]
    [InlineData("  equals  ")]
    public void TryParse_ShouldNormalizeOperatorCasingAndWhitespace(string wire)
    {
        // The payload is hand-authorable through the admin UI's JSON escape hatch, so a casing
        // difference is not a meaningful failure.
        var json =
            $"{{\"version\":1,\"visibleWhen\":{{\"fieldKey\":\"f\",\"operator\":\"{wire}\",\"value\":\"x\"}}}}";

        FieldVisibilityExpression
            .TryParse(json, out _, out var reason)
            .Should()
            .BeTrue(because: reason);
    }

    [Fact]
    public void TryParse_ShouldRejectAnUnknownOperator_RatherThanFallingBackToOne()
    {
        var json =
            """{"version":1,"visibleWhen":{"fieldKey":"f","operator":"matches","value":"x"}}""";

        FieldVisibilityExpression
            .TryParse(json, out var expression, out var reason)
            .Should()
            .BeFalse();
        expression.Should().BeNull();
        reason.Should().Contain("matches");
    }

    [Fact]
    public void TryParse_ShouldRejectANumericOperator_BecauseTheWireVocabularyIsClosed()
    {
        // Enum.TryParse would accept "0" and silently bind it to Equals, turning any future enum
        // member added for internal use into an accidental public API. The explicit map does not.
        var json = """{"version":1,"visibleWhen":{"fieldKey":"f","operator":"0","value":"x"}}""";

        FieldVisibilityExpression.TryParse(json, out _, out _).Should().BeFalse();
    }

    [Fact]
    public void TryParse_ShouldRejectAnUnsupportedVersion_AndNameBoth()
    {
        var json =
            """{"version":2,"visibleWhen":{"fieldKey":"f","operator":"equals","value":"x"}}""";

        FieldVisibilityExpression.TryParse(json, out _, out var reason).Should().BeFalse();
        // Both numbers, so an operator reading a log can tell "too new" from "corrupt".
        reason.Should().Contain("2").And.Contain("1");
    }

    [Fact]
    public void TryParse_ShouldRejectVersionZero_WhichIsWhatAnAbsentVersionDeserializesTo()
    {
        // A payload written before the envelope existed has no "version" property at all, which
        // deserializes to 0. It must not be silently treated as v1.
        var json = """{"visibleWhen":{"fieldKey":"f","operator":"equals","value":"x"}}""";

        FieldVisibilityExpression.TryParse(json, out _, out _).Should().BeFalse();
    }

    [Theory]
    [InlineData(null, "empty")]
    [InlineData("", "empty")]
    [InlineData("   ", "empty")]
    [InlineData("not json at all", "valid JSON")]
    [InlineData("{", "valid JSON")]
    [InlineData("""{"version":1}""", "visibleWhen")]
    [InlineData("""{"version":1,"visibleWhen":{"operator":"equals","value":"x"}}""", "fieldKey")]
    [InlineData(
        """{"version":1,"visibleWhen":{"fieldKey":"  ","operator":"equals","value":"x"}}""",
        "fieldKey"
    )]
    public void TryParse_ShouldRejectStructurallyBrokenPayloads_WithAnActionableReason(
        string? json,
        string expectedInReason
    )
    {
        FieldVisibilityExpression
            .TryParse(json, out var expression, out var reason)
            .Should()
            .BeFalse();
        expression.Should().BeNull();
        reason.Should().NotBeNullOrWhiteSpace();
        reason!.Should().Contain(expectedInReason);
    }

    [Theory]
    // Zero-arity operators must not carry a comparand...
    [InlineData(
        """{"version":1,"visibleWhen":{"fieldKey":"f","operator":"isEmpty","value":"x"}}""",
        "takes no"
    )]
    // ...single-arity must carry one...
    [InlineData(
        """{"version":1,"visibleWhen":{"fieldKey":"f","operator":"equals"}}""",
        "requires a 'value'"
    )]
    [InlineData(
        """{"version":1,"visibleWhen":{"fieldKey":"f","operator":"equals","value":null}}""",
        "requires a 'value'"
    )]
    // ...and list-arity must carry a NON-EMPTY array. An empty array would make `in` match nothing
    // and `notIn` match everything, which is a rule that silently does nothing useful.
    [InlineData(
        """{"version":1,"visibleWhen":{"fieldKey":"f","operator":"in","value":"x"}}""",
        "array"
    )]
    [InlineData(
        """{"version":1,"visibleWhen":{"fieldKey":"f","operator":"in","value":[]}}""",
        "non-empty"
    )]
    public void TryParse_ShouldEnforceOperatorArity(string json, string expectedInReason)
    {
        FieldVisibilityExpression.TryParse(json, out _, out var reason).Should().BeFalse();
        reason.Should().Contain(expectedInReason);
    }

    [Fact]
    public void TryParse_ShouldAcceptAZeroArityOperatorWithAnExplicitNullValue()
    {
        // An explicit null is indistinguishable from an absent property for a zero-arity operator, and
        // some serializers emit it. Accepted rather than rejected -- unlike a REAL value, which is
        // rejected above, because that indicates the author misunderstood the operator.
        var json =
            """{"version":1,"visibleWhen":{"fieldKey":"f","operator":"isEmpty","value":null}}""";

        FieldVisibilityExpression
            .TryParse(json, out var expression, out var reason)
            .Should()
            .BeTrue(because: reason);
        expression!.VisibleWhen.Value.Should().BeNull();
    }

    [Fact]
    public void TryParse_ShouldTrimTheFieldKey()
    {
        var json = """{"version":1,"visibleWhen":{"fieldKey":"  status  ","operator":"isEmpty"}}""";

        FieldVisibilityExpression.TryParse(json, out var expression, out _).Should().BeTrue();
        expression!.VisibleWhen.FieldKey.Should().Be("status");
    }

    [Fact]
    public void TryParse_ShouldAcceptCaseInsensitivePropertyNames()
    {
        var json =
            """{"Version":1,"VisibleWhen":{"FieldKey":"f","Operator":"equals","Value":"x"}}""";

        FieldVisibilityExpression
            .TryParse(json, out _, out var reason)
            .Should()
            .BeTrue(because: reason);
    }

    [Fact]
    public void ToJson_ShouldRoundTrip()
    {
        FieldVisibilityExpression.TryParse(ValidEquals, out var original, out _).Should().BeTrue();

        var reparsedOk = FieldVisibilityExpression.TryParse(
            original!.ToJson(),
            out var reparsed,
            out var reason
        );

        reparsedOk.Should().BeTrue(because: reason);
        reparsed!.Version.Should().Be(original.Version);
        reparsed.VisibleWhen.FieldKey.Should().Be(original.VisibleWhen.FieldKey);
        reparsed.VisibleWhen.Operator.Should().Be(original.VisibleWhen.Operator);
        reparsed
            .VisibleWhen.Value!.Value.GetString()
            .Should()
            .Be(original.VisibleWhen.Value!.Value.GetString());
    }

    [Fact]
    public void ToJson_ShouldRoundTripEveryOperator_SoNoWireNameIsUnmapped()
    {
        // Guards ToWireOperator's throw-on-unmapped branch: adding an enum member without a wire name
        // fails here rather than at runtime inside a read path.
        foreach (var op in Enum.GetValues<FieldVisibilityOperator>())
        {
            var value = FieldVisibilityExpression.OperatorArity(op) switch
            {
                FieldVisibilityExpression.ConditionArity.None => "",
                FieldVisibilityExpression.ConditionArity.List => ",\"value\":[\"a\"]",
                _ => ",\"value\":\"x\"",
            };
            var wire = FieldVisibilityExpression.ToWireOperator(op);
            var json =
                $"{{\"version\":1,\"visibleWhen\":{{\"fieldKey\":\"f\",\"operator\":\"{wire}\"{value}}}}}";

            FieldVisibilityExpression
                .TryParse(json, out var parsed, out var reason)
                .Should()
                .BeTrue(because: $"{op} -> '{wire}': {reason}");
            parsed!.VisibleWhen.Operator.Should().Be(op);
        }
    }
}
