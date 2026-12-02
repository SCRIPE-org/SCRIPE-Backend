using AstraFlow.Assertions;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.VisibilityRules;

/// <summary>
/// Evaluator tests for row 5.3 <c>Context</c> rules.
///
/// This is the one part of row 5.3 that can be tested exhaustively — it is pure — and it is where every
/// correctness question lives, so the coverage here is deliberately dense. Two invariants are asserted
/// repeatedly rather than once, because both are silent when broken: a hidden field's decision must never
/// depend on the caller, and a diagnostic must never carry a record value.
/// </summary>
public sealed class FieldVisibilityEvaluatorTests
{
    private readonly FieldVisibilityEvaluator _sut = new();

    /// <summary>OrdinalIgnoreCase, as ruling R16 pins it — the evaluator's contract requires it.</summary>
    private static Dictionary<string, object?> Values(params (string Key, object? Value)[] pairs)
    {
        var map = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in pairs)
        {
            map[key] = value;
        }
        return map;
    }

    private static FieldVisibilityRuleInput Rule(
        string target,
        string operandKey,
        string op,
        string? valueJson = null,
        int priority = 0,
        Guid? id = null
    )
    {
        var value = valueJson is null ? "" : $",\"value\":{valueJson}";
        return new FieldVisibilityRuleInput(
            target,
            $"{{\"version\":1,\"visibleWhen\":{{\"fieldKey\":\"{operandKey}\",\"operator\":\"{op}\"{value}}}}}",
            priority,
            id ?? Guid.NewGuid()
        );
    }

    [Fact]
    public void Evaluate_ShouldHideNothing_WhenThereAreNoRules()
    {
        var result = _sut.Evaluate([], Values(("a", "x")));

        result.HiddenFieldKeys.Should().BeEmpty();
        result.Diagnostics.Should().BeEmpty();
        // The overwhelmingly common case returns the shared instance rather than allocating.
        result.Should().BeSameAs(FieldVisibilityResult.NothingHidden);
    }

    [Fact]
    public void Evaluate_ShouldKeepTheFieldVisible_WhenTheConditionIsSatisfied()
    {
        var result = _sut.Evaluate(
            [Rule("reason", "status", "equals", "\"terminated\"")],
            Values(("status", "terminated"))
        );

        result.HiddenFieldKeys.Should().BeEmpty();
        result.Diagnostics.Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_ShouldHideTheField_WhenTheConditionIsNotSatisfied()
    {
        var result = _sut.Evaluate(
            [Rule("reason", "status", "equals", "\"terminated\"")],
            Values(("status", "active"))
        );

        result.HiddenFieldKeys.Should().BeEquivalentTo(["reason"]);
        result.Diagnostics.Should().HaveCount(1);
    }

    [Fact]
    public void Evaluate_ShouldMatchStringsCaseInsensitively()
    {
        // Ruling R16's neighbourhood: an operator authoring "Terminated" against a stored "terminated"
        // means the same rule, and every other name-ish comparison here is case-insensitive.
        var result = _sut.Evaluate(
            [Rule("reason", "status", "equals", "\"TERMINATED\"")],
            Values(("status", "terminated"))
        );

        result.HiddenFieldKeys.Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_ShouldTrimBothSides_WhenComparingStrings()
    {
        var result = _sut.Evaluate(
            [Rule("reason", "status", "equals", "\"  terminated \"")],
            Values(("status", "terminated  "))
        );

        result.HiddenFieldKeys.Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_ShouldResolveTheOperandCaseInsensitively()
    {
        // The rule names "Status"; the value map is keyed "status". R16 pins this, and getting it wrong
        // would hide the field for a reason that looks like a data problem.
        var result = _sut.Evaluate(
            [Rule("reason", "Status", "equals", "\"terminated\"")],
            Values(("status", "terminated"))
        );

        result.HiddenFieldKeys.Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_ShouldHide_WhenTheOperandKeyIsAbsentEntirely()
    {
        // An absent operand is the deleted-field and deactivated-field case (rulings R2b, R15). It must
        // never read as a match: otherwise deleting one field silently hides another.
        var result = _sut.Evaluate(
            [Rule("reason", "status", "equals", "\"terminated\"")],
            Values(("unrelated", "x"))
        );

        result.HiddenFieldKeys.Should().BeEquivalentTo(["reason"]);
    }

    [Fact]
    public void Evaluate_ShouldTreatAnAbsentOperandAsSatisfying_NotEquals()
    {
        // "show B when A is not X" on a record where A was never set: A is genuinely not X, so B shows.
        // Asserted because the opposite reading is equally arguable and would be a silent behaviour
        // difference.
        var result = _sut.Evaluate(
            [Rule("reason", "status", "notEquals", "\"terminated\"")],
            Values()
        );

        result.HiddenFieldKeys.Should().BeEmpty();
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("   ", true)]
    [InlineData("x", false)]
    public void Evaluate_ShouldTreatNullAndWhitespaceAsEmpty(object? stored, bool isEmpty)
    {
        // Matches IValueTypeHandler.IsEmpty's own definition, so a rule agrees with the required-field
        // check about what "no value" means.
        var result = _sut.Evaluate(
            [Rule("reason", "status", "isEmpty")],
            Values(("status", stored))
        );

        result.HiddenFieldKeys.Should().HaveCount(isEmpty ? 0 : 1);
    }

    [Fact]
    public void Evaluate_ShouldTreatAnEmptyCollectionAsEmpty_ForMultiSelectShapedValues()
    {
        var empty = _sut.Evaluate(
            [Rule("reason", "tags", "isEmpty")],
            Values(("tags", new List<string>()))
        );
        var blanks = _sut.Evaluate(
            [Rule("reason", "tags", "isEmpty")],
            Values(("tags", new List<string?> { null, "  " }))
        );
        var populated = _sut.Evaluate(
            [Rule("reason", "tags", "isEmpty")],
            Values(("tags", new List<string> { "a" }))
        );

        empty.HiddenFieldKeys.Should().BeEmpty();
        blanks.HiddenFieldKeys.Should().BeEmpty();
        populated.HiddenFieldKeys.Should().BeEquivalentTo(["reason"]);
    }

    [Fact]
    public void Evaluate_ShouldNotMisreadANonEmptyStringAsACollection()
    {
        // string IS IEnumerable, so ordering the pattern-match arms wrongly would route every string
        // through the collection branch -- and an all-whitespace string would then read as NON-empty,
        // inverting the check.
        var result = _sut.Evaluate(
            [Rule("reason", "status", "isNotEmpty")],
            Values(("status", "abc"))
        );

        result.HiddenFieldKeys.Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_ShouldCompareBooleans_WhetherStoredAsBoolOrText()
    {
        // Value-type projections return booleans in both shapes depending on the column read.
        foreach (object stored in new object[] { true, "true", "True" })
        {
            var result = _sut.Evaluate(
                [Rule("notes", "flag", "equals", "true")],
                Values(("flag", stored))
            );
            result
                .HiddenFieldKeys.Should()
                .BeEmpty(because: $"stored as {stored.GetType().Name} '{stored}'");
        }

        _sut.Evaluate([Rule("notes", "flag", "equals", "true")], Values(("flag", false)))
            .HiddenFieldKeys.Should()
            .BeEquivalentTo(["notes"]);
    }

    [Fact]
    public void Evaluate_ShouldCompareNumbers_AcrossClrNumericTypesAndText()
    {
        foreach (object stored in new object[] { 10, 10L, 10m, 10.0d, "10" })
        {
            _sut.Evaluate([Rule("b", "n", "equals", "10")], Values(("n", stored)))
                .HiddenFieldKeys.Should()
                .BeEmpty(because: $"stored as {stored.GetType().Name}");
        }
    }

    [Theory]
    [InlineData(15, true)]
    [InlineData(10, false)]
    [InlineData(5, false)]
    public void Evaluate_ShouldOrderNumbers(int stored, bool visible)
    {
        // Strictly greater: 10 > 10 is false.
        var result = _sut.Evaluate([Rule("b", "n", "greaterThan", "10")], Values(("n", stored)));

        result.HiddenFieldKeys.Should().HaveCount(visible ? 0 : 1);
    }

    [Fact]
    public void Evaluate_ShouldNotFallBackToLexicographicOrdering()
    {
        // THE CLASSIC SILENT-WRONG-ANSWER BUG. As text, "9" > "10". As numbers it is not. A rule that
        // quietly orders wrong is worse than one that reports it cannot, so an unorderable pair hides
        // and reports rather than guessing.
        var result = _sut.Evaluate([Rule("b", "n", "greaterThan", "10")], Values(("n", "9")));

        result.HiddenFieldKeys.Should().BeEquivalentTo(["b"]);
    }

    [Fact]
    public void Evaluate_ShouldReportDistinctly_WhenAnOrderingIsNotPossible()
    {
        var result = _sut.Evaluate(
            [Rule("b", "n", "greaterThan", "10")],
            Values(("n", "not a number"))
        );

        result.HiddenFieldKeys.Should().BeEquivalentTo(["b"]);
        result.Diagnostics.Single().Reason.Should().Contain("cannot be ordered");
    }

    [Fact]
    public void Evaluate_ShouldHideAndReport_WhenAnOrderingOperandIsAbsent()
    {
        // "salary > 1000" cannot be true of a record with no salary.
        var result = _sut.Evaluate([Rule("b", "salary", "greaterThan", "1000")], Values());

        result.HiddenFieldKeys.Should().BeEquivalentTo(["b"]);
        result.Diagnostics.Single().Reason.Should().Contain("cannot be ordered");
    }

    [Fact]
    public void Evaluate_ShouldCompareDates_AcrossDateOnlyDateTimeAndText()
    {
        foreach (
            object stored in new object[]
            {
                new DateOnly(2026, 8, 19),
                new DateTime(2026, 8, 19, 0, 0, 0, DateTimeKind.Utc),
                "2026-08-19",
            }
        )
        {
            _sut.Evaluate([Rule("b", "d", "equals", "\"2026-08-19\"")], Values(("d", stored)))
                .HiddenFieldKeys.Should()
                .BeEmpty(because: $"stored as {stored.GetType().Name}");
        }
    }

    [Fact]
    public void Evaluate_ShouldOrderDates()
    {
        var later = _sut.Evaluate(
            [Rule("b", "d", "greaterThan", "\"2026-01-01\"")],
            Values(("d", new DateOnly(2026, 8, 19)))
        );
        var earlier = _sut.Evaluate(
            [Rule("b", "d", "lessThan", "\"2026-01-01\"")],
            Values(("d", new DateOnly(2026, 8, 19)))
        );

        later.HiddenFieldKeys.Should().BeEmpty();
        earlier.HiddenFieldKeys.Should().BeEquivalentTo(["b"]);
    }

    [Fact]
    public void Evaluate_ShouldNotProbeANumericOperandAsADate()
    {
        // A bare number must not switch to date semantics just because some numbers parse as dates in
        // some cultures. The comparand here is a number, so numeric ordering applies.
        var result = _sut.Evaluate([Rule("b", "n", "greaterThan", "2020")], Values(("n", 2026)));

        result.HiddenFieldKeys.Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_ShouldHandleInAndNotIn()
    {
        var inMatch = _sut.Evaluate([Rule("b", "s", "in", "[\"a\",\"b\"]")], Values(("s", "B")));
        var inMiss = _sut.Evaluate([Rule("b", "s", "in", "[\"a\",\"b\"]")], Values(("s", "c")));
        var notInMatch = _sut.Evaluate(
            [Rule("b", "s", "notIn", "[\"a\",\"b\"]")],
            Values(("s", "c"))
        );
        var notInMiss = _sut.Evaluate(
            [Rule("b", "s", "notIn", "[\"a\",\"b\"]")],
            Values(("s", "a"))
        );

        inMatch.HiddenFieldKeys.Should().BeEmpty();
        inMiss.HiddenFieldKeys.Should().BeEquivalentTo(["b"]);
        notInMatch.HiddenFieldKeys.Should().BeEmpty();
        notInMiss.HiddenFieldKeys.Should().BeEquivalentTo(["b"]);
    }

    [Fact]
    public void Evaluate_ShouldHideAndReport_WhenTheExpressionCannotBeParsed()
    {
        // The malformed-rule policy: HIDE, do not ignore. Hiding is free because a hidden field's value
        // is preserved on save (PD-7), and ignoring would silently show a field someone asked to hide.
        // This deliberately diverges from Tier 1's resolver, which fails OPEN -- see the interface doc.
        var rule = new FieldVisibilityRuleInput("reason", "{ not json", 0, Guid.NewGuid());

        var result = _sut.Evaluate([rule], Values(("status", "active")));

        result.HiddenFieldKeys.Should().BeEquivalentTo(["reason"]);
        result.Diagnostics.Single().Reason.Should().Contain("could not be read");
    }

    [Fact]
    public void Evaluate_ShouldHideAndReport_WhenTheExpressionVersionIsFromTheFuture()
    {
        var rule = new FieldVisibilityRuleInput(
            "reason",
            """{"version":99,"visibleWhen":{"fieldKey":"status","operator":"equals","value":"x"}}""",
            0,
            Guid.NewGuid()
        );

        var result = _sut.Evaluate([rule], Values(("status", "x")));

        // Hidden even though the condition WOULD have matched -- a build that cannot read the rule
        // cannot claim the rule is satisfied.
        result.HiddenFieldKeys.Should().BeEquivalentTo(["reason"]);
    }

    [Fact]
    public void Evaluate_ShouldHideWhenAnyRuleIsUnsatisfied_NotWhenAllAre()
    {
        // The combination rule: visibility is the AND of every rule's condition, so adding a rule can
        // only ever hide more. A first-match-wins or OR reading would let an added rule REVEAL a field.
        var rules = new[]
        {
            Rule("reason", "status", "equals", "\"terminated\"", priority: 0),
            Rule("reason", "region", "equals", "\"emea\"", priority: 1),
        };

        var bothMet = _sut.Evaluate(rules, Values(("status", "terminated"), ("region", "emea")));
        var oneMet = _sut.Evaluate(rules, Values(("status", "terminated"), ("region", "apac")));

        bothMet.HiddenFieldKeys.Should().BeEmpty();
        oneMet.HiddenFieldKeys.Should().BeEquivalentTo(["reason"]);
    }

    [Fact]
    public void Evaluate_ShouldBeIndependentOfRuleOrder()
    {
        // AND is commutative, which is exactly why Priority is documented as diagnostic-only and does
        // not select a winner. If this ever fails, Priority has silently acquired precedence semantics.
        var a = Rule("reason", "status", "equals", "\"terminated\"", priority: 5);
        var b = Rule("reason", "region", "equals", "\"emea\"", priority: 1);
        var values = Values(("status", "active"), ("region", "emea"));

        _sut.Evaluate([a, b], values)
            .HiddenFieldKeys.Should()
            .BeEquivalentTo(_sut.Evaluate([b, a], values).HiddenFieldKeys);
    }

    [Fact]
    public void Evaluate_ShouldOrderDiagnosticsDeterministically_ByPriorityThenId()
    {
        var low = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var high = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var rules = new[]
        {
            Rule("b", "x", "equals", "\"yes\"", priority: 2, id: high),
            Rule("a", "x", "equals", "\"yes\"", priority: 1, id: high),
            // Same priority as the one above, distinguished only by id -- without the id tie-break the
            // report order would depend on whatever order the repository returned.
            Rule("c", "x", "equals", "\"yes\"", priority: 1, id: low),
        };

        var result = _sut.Evaluate(rules, Values(("x", "no")));

        result.Diagnostics.Select(d => d.FieldKey).Should().Equal("c", "a", "b");
    }

    [Fact]
    public void Evaluate_ShouldNeverPutARecordValueInADiagnostic()
    {
        // Diagnostics travel to logs and to the rule-configuration surface, neither of which is gated on
        // the host record's read permission. Echoing an operand's value there would be a disclosure
        // through a diagnostic channel.
        const string secret = "SUPER-SECRET-SALARY-987654";
        var rules = new[]
        {
            Rule("target", "salary", "equals", "\"1\""),
            Rule("target2", "salary", "greaterThan", "1"),
            new FieldVisibilityRuleInput("target3", "{ broken", 0, Guid.NewGuid()),
        };

        var result = _sut.Evaluate(rules, Values(("salary", secret)));

        result.Diagnostics.Should().NotBeEmpty();
        foreach (var diagnostic in result.Diagnostics)
        {
            diagnostic.Reason.Should().NotContain(secret);
        }
    }

    [Fact]
    public void Evaluate_ShouldHideOnlyTheTarget_NotTheOperand()
    {
        var result = _sut.Evaluate(
            [Rule("reason", "status", "equals", "\"terminated\"")],
            Values(("status", "active"), ("reason", "old"))
        );

        result.HiddenFieldKeys.Should().BeEquivalentTo(["reason"]);
        result.HiddenFieldKeys.Should().NotContain("status");
    }

    [Fact]
    public void Evaluate_ShouldReturnACaseInsensitiveHiddenSet()
    {
        // The consumer checks membership with the definition's own Key casing, which need not match the
        // rule's target casing.
        var result = _sut.Evaluate(
            [Rule("Reason", "status", "equals", "\"terminated\"")],
            Values(("status", "active"))
        );

        result.HiddenFieldKeys.Contains("reason").Should().BeTrue();
    }

    [Theory]
    [InlineData(FieldVisibilityRuleType.Permission)]
    [InlineData(FieldVisibilityRuleType.Role)]
    public void Evaluate_ShouldHideAndExplain_ForARuleTypeThisWaveDoesNotEvaluate(
        FieldVisibilityRuleType ruleType
    )
    {
        // Ruling R1 refuses these at creation, but that refusal is application-layer only -- RuleType
        // carries no CHECK constraint -- so a hand-inserted or future-version row can still arrive.
        // The payload here is a perfectly VALID Context expression that WOULD be satisfied, so this
        // test fails if the rule type is ignored rather than honoured.
        var rule = new FieldVisibilityRuleInput(
            "reason",
            """{"version":1,"visibleWhen":{"fieldKey":"status","operator":"equals","value":"active"}}""",
            0,
            Guid.NewGuid(),
            ruleType
        );

        var result = _sut.Evaluate([rule], Values(("status", "active")));

        result.HiddenFieldKeys.Should().BeEquivalentTo(["reason"]);
        // Names the real cause. Reporting this as "could not be read" would be true but send an
        // operator hunting a JSON syntax error that is not there.
        result.Diagnostics.Single().Reason.Should().Contain("field-level security");
    }

    [Fact]
    public void Evaluate_ShouldDefaultToContext_SoExistingCallersNeedNoChange()
    {
        // The RuleType parameter is optional with a Context default: every caller in this wave loads
        // real rows and passes the stored type, but the default keeps the record constructible in tests
        // and by future callers without silently opting them into "not evaluated here".
        var rule = new FieldVisibilityRuleInput(
            "reason",
            """{"version":1,"visibleWhen":{"fieldKey":"status","operator":"equals","value":"active"}}""",
            0,
            Guid.NewGuid()
        );

        rule.RuleType.Should().Be(FieldVisibilityRuleType.Context);
        _sut.Evaluate([rule], Values(("status", "active"))).HiddenFieldKeys.Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_ShouldRejectNullArguments()
    {
        var act = () => _sut.Evaluate(null!, Values());
        var act2 = () => _sut.Evaluate([], null!);

        act.Should().Throw<ArgumentNullException>();
        act2.Should().Throw<ArgumentNullException>();
    }
}
