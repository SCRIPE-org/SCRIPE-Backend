using AwesomeAssertions;
using CustomFields.Application.TypeChange;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using Xunit;

namespace CustomFields.Application.Tests.TypeChange;

/// <summary>
/// The conversion matrix for row 6.2. Two properties matter more than any individual case: that the
/// allowlist is closed (everything unnamed is refused), and that a row which cannot convert is left
/// untouched rather than cleared.
/// </summary>
public class ValueTypeConversionTests
{
    private static readonly CustomFieldValueType[] AllTypes =
        Enum.GetValues<CustomFieldValueType>();

    private static EntityFieldValue Value() =>
        new()
        {
            Id = Guid.NewGuid(),
            EntityTypeKey = "party.person",
            OwnerEntityId = Guid.NewGuid(),
            FieldDefinitionId = Guid.NewGuid(),
            FieldVersionId = Guid.NewGuid(),
        };

    // ── The allowlist is closed ──────────────────────────────────────────────────────────────

    [Fact]
    public void Every_pair_not_explicitly_allowed_is_impossible()
    {
        // The property that makes this matrix safe to extend. A new value type is unconvertible until
        // somebody writes its rules deliberately, rather than inheriting a permissive default. If this
        // count ever grows without a matching test below, the matrix widened by accident.
        // Five source-target families, down from sixteen pairs. An adversarial review of the first
        // cut found eleven of them classified convertible while unable to produce a correct result --
        // see ValueTypeConversion.Classify for the withdrawal reason of each group. Refusing is safe;
        // claiming a conversion that silently corrupts is not.
        var allowed = new HashSet<(CustomFieldValueType, CustomFieldValueType)>
        {
            (CustomFieldValueType.Text, CustomFieldValueType.LongText),
            (CustomFieldValueType.LongText, CustomFieldValueType.Text),
            (CustomFieldValueType.Number, CustomFieldValueType.Text),
            (CustomFieldValueType.Number, CustomFieldValueType.LongText),
            (CustomFieldValueType.Percent, CustomFieldValueType.Text),
            (CustomFieldValueType.Rating, CustomFieldValueType.Text),
            (CustomFieldValueType.Text, CustomFieldValueType.Number),
            (CustomFieldValueType.Percent, CustomFieldValueType.Number),
            (CustomFieldValueType.Rating, CustomFieldValueType.Number),
        };

        var unexpected = new List<string>();

        foreach (var from in AllTypes)
        {
            foreach (var to in AllTypes)
            {
                if (from == to)
                {
                    ValueTypeConversion
                        .Classify(from, to)
                        .Should()
                        .Be(ConversionKind.NoChange, $"{from} to itself");
                    continue;
                }

                var kind = ValueTypeConversion.Classify(from, to);
                var isAllowed = allowed.Contains((from, to));

                if (isAllowed && kind == ConversionKind.Impossible)
                {
                    unexpected.Add($"{from}->{to} should be allowed but is Impossible");
                }

                if (!isAllowed && kind != ConversionKind.Impossible)
                {
                    unexpected.Add($"{from}->{to} is {kind} but is not on the allowlist");
                }
            }
        }

        unexpected.Should().BeEmpty();
    }

    [Fact]
    public void The_matrix_covers_every_declared_value_type_as_a_source_and_a_target()
    {
        // Guards against a new enum member being added and silently never classified at all, which
        // would throw rather than refuse.
        foreach (var from in AllTypes)
        {
            foreach (var to in AllTypes)
            {
                var act = () => ValueTypeConversion.Classify(from, to);
                act.Should().NotThrow($"{from} -> {to}");
            }
        }
    }

    [Theory]
    [InlineData(CustomFieldValueType.Color, CustomFieldValueType.Duration)]
    [InlineData(CustomFieldValueType.Phone, CustomFieldValueType.Rating)]
    [InlineData(CustomFieldValueType.Boolean, CustomFieldValueType.Currency)]
    [InlineData(CustomFieldValueType.Email, CustomFieldValueType.Date)]
    public void A_nonsense_conversion_is_refused_outright(
        CustomFieldValueType from,
        CustomFieldValueType to
    )
    {
        ValueTypeConversion.Classify(from, to).Should().Be(ConversionKind.Impossible);
        ValueTypeConversion
            .RequiresConfirmation(from, to)
            .Should()
            .BeFalse("an impossible conversion must never be offered behind a force flag");
    }

    [Fact]
    public void Converting_a_type_to_itself_is_refused_by_the_converter_too()
    {
        var value = Value();

        ValueTypeConversion
            .Convert(value, CustomFieldValueType.Text, CustomFieldValueType.Text, [])
            .Converted.Should()
            .BeFalse();
    }

    // ── Confirmation is required exactly for lossy ────────────────────────────────────────────

    // ── Text moves ───────────────────────────────────────────────────────────────────────────

    [Fact]
    public void Text_to_LongText_moves_the_string_and_clears_the_source()
    {
        var v = Value();
        v.ValueText = "hello";

        ValueTypeConversion
            .Convert(v, CustomFieldValueType.Text, CustomFieldValueType.LongText, [])
            .Converted.Should()
            .BeTrue();

        v.ValueLongText.Should().Be("hello");
        v.ValueText.Should()
            .BeNull("leaving both populated would break the one-column-per-value rule");
    }

    [Fact]
    public void LongText_within_the_text_limit_converts()
    {
        var v = Value();
        v.ValueLongText = new string('x', ValueTypeConversion.TextMaxLength);

        ValueTypeConversion
            .Convert(v, CustomFieldValueType.LongText, CustomFieldValueType.Text, [])
            .Converted.Should()
            .BeTrue();

        v.ValueText.Should().HaveLength(ValueTypeConversion.TextMaxLength);
        v.ValueLongText.Should().BeNull();
    }

    [Fact]
    public void LongText_over_the_text_limit_is_refused_and_the_row_is_untouched()
    {
        // The single most important behaviour in this file. Truncating would silently destroy the tail
        // of somebody's text, and clearing would destroy all of it.
        var original = new string('x', ValueTypeConversion.TextMaxLength + 1);
        var v = Value();
        v.ValueLongText = original;

        var result = ValueTypeConversion.Convert(
            v,
            CustomFieldValueType.LongText,
            CustomFieldValueType.Text,
            []
        );

        result.Converted.Should().BeFalse();
        result.Reason.Should().Contain(ValueTypeConversion.TextMaxLength.ToString());
        v.ValueLongText.Should().Be(original, "a failed row must be left exactly as it was");
        v.ValueText.Should().BeNull();
    }

    // ── Numeric ──────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void Number_to_Text_formats_with_the_invariant_culture()
    {
        var v = Value();
        v.ValueNumber = 1234.56m;

        ValueTypeConversion.Convert(v, CustomFieldValueType.Number, CustomFieldValueType.Text, []);

        v.ValueText.Should()
            .Be("1234.56", "a comma separator would not parse back on another host");
        v.ValueNumber.Should().BeNull();
    }

    [Theory]
    [InlineData("42", 42)]
    [InlineData("-7.5", -7.5)]
    [InlineData("0", 0)]
    public void Text_that_parses_becomes_a_number(string text, double expected)
    {
        var v = Value();
        v.ValueText = text;

        ValueTypeConversion
            .Convert(v, CustomFieldValueType.Text, CustomFieldValueType.Number, [])
            .Converted.Should()
            .BeTrue();

        v.ValueNumber.Should().Be((decimal)expected);
        v.ValueText.Should().BeNull();
    }

    [Theory]
    [InlineData("not a number")]
    [InlineData("12abc")]
    // "1,5" is the case that matters. NumberStyles.Number would read it as the thousands-grouped 15
    // -- a silent ten-fold corruption of a value a European user typed meaning one-and-a-half. This
    // test found that defect in the converter; it is not merely documenting a choice.
    [InlineData("1,5")]
    [InlineData("1,000")]
    [InlineData("1e5")]
    [InlineData("1 000")]
    public void Text_that_does_not_parse_is_refused_and_left_alone(string text)
    {
        var v = Value();
        v.ValueText = text;

        var result = ValueTypeConversion.Convert(
            v,
            CustomFieldValueType.Text,
            CustomFieldValueType.Number,
            []
        );

        result.Converted.Should().BeFalse();
        v.ValueText.Should().Be(text);
        v.ValueNumber.Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void An_empty_text_value_converts_to_an_empty_number(string? text)
    {
        // Empty in, empty out. Nothing was lost, so refusing would block a whole job over rows that
        // held nothing.
        var v = Value();
        v.ValueText = text;

        ValueTypeConversion
            .Convert(v, CustomFieldValueType.Text, CustomFieldValueType.Number, [])
            .Converted.Should()
            .BeTrue();

        v.ValueNumber.Should().BeNull();
    }

    // ── Dates ────────────────────────────────────────────────────────────────────────────────

    // ── Choice ───────────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(CustomFieldValueType.LongText, CustomFieldValueType.Text)]
    [InlineData(CustomFieldValueType.Text, CustomFieldValueType.Number)]
    public void A_lossy_conversion_requires_confirmation(
        CustomFieldValueType from,
        CustomFieldValueType to
    )
    {
        ValueTypeConversion.Classify(from, to).Should().Be(ConversionKind.Lossy);
        ValueTypeConversion.RequiresConfirmation(from, to).Should().BeTrue();
    }

    [Theory]
    [InlineData(CustomFieldValueType.Text, CustomFieldValueType.LongText)]
    [InlineData(CustomFieldValueType.Percent, CustomFieldValueType.Number)]
    [InlineData(CustomFieldValueType.Rating, CustomFieldValueType.Number)]
    public void A_lossless_conversion_needs_no_confirmation(
        CustomFieldValueType from,
        CustomFieldValueType to
    )
    {
        ValueTypeConversion.Classify(from, to).Should().Be(ConversionKind.Lossless);
        ValueTypeConversion.RequiresConfirmation(from, to).Should().BeFalse();
    }

    [Fact]
    public void Percent_to_Number_moves_nothing_because_it_is_the_same_column()
    {
        var v = Value();
        v.ValueNumber = 55m;

        ValueTypeConversion
            .Convert(v, CustomFieldValueType.Percent, CustomFieldValueType.Number, [])
            .Converted.Should()
            .BeTrue();

        v.ValueNumber.Should().Be(55m);
    }

    [Theory]
    // Each of these was on the first cut's allowlist and each was withdrawn for a specific defect
    // rather than out of caution. Named individually so re-admitting one has to delete a line here,
    // instead of slipping back in unnoticed.
    [InlineData(CustomFieldValueType.Number, CustomFieldValueType.Percent)] // no 0..100 check, and classified Lossless so nothing warned
    [InlineData(CustomFieldValueType.Text, CustomFieldValueType.Percent)] // no 0..100 check
    [InlineData(CustomFieldValueType.Number, CustomFieldValueType.Rating)] // checked wholeness, never the 1..5 bound
    [InlineData(CustomFieldValueType.Select, CustomFieldValueType.MultiSelect)] // cannot create the child rows
    [InlineData(CustomFieldValueType.MultiSelect, CustomFieldValueType.Select)] // cannot delete them, and rollback cannot restore them
    [InlineData(CustomFieldValueType.Date, CustomFieldValueType.DateTime)] // reads ValueDateOnly; a legacy row holds ValueDate
    [InlineData(CustomFieldValueType.DateTime, CustomFieldValueType.Date)] // same, in reverse
    public void A_withdrawn_conversion_stays_refused(
        CustomFieldValueType from,
        CustomFieldValueType to
    )
    {
        ValueTypeConversion.Classify(from, to).Should().Be(ConversionKind.Impossible);
        ValueTypeConversion.Convert(Value(), from, to, []).Converted.Should().BeFalse();
    }
}
