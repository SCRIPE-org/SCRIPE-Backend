using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Wave 3.3 Backend Task B (pre-plan analysis ruling R3). Mirrors
/// PhoneValueTypeHandlerTests' shape for the shared concerns (Descriptor,
/// Write/Project/IsEmpty) and its "hand-rolled grammar, boundary cases"
/// approach, plus the accept-and-normalise padding behaviour Phone has no
/// equivalent of -- pinned directly by
/// <see cref="Validate_NormalisesUnpaddedComponents_ToZeroPaddedCanonicalForm"/>.
/// </summary>
public sealed class TimeValueTypeHandlerTests
{
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private TimeValueTypeHandler CreateHandler() => new(_localizer);

    [Fact]
    public void Type_ShouldBeTime() => CreateHandler().Type.Should().Be(CustomFieldValueType.Time);

    [Fact]
    public void Descriptor_ShouldMatchFrontendCatalog()
    {
        var descriptor = CreateHandler().Descriptor;

        descriptor.LabelKey.Should().Be("customField.valueTypes.time");
        descriptor.BadgeVariant.Should().Be("warning");
        descriptor.HasPlaceholder.Should().BeFalse();
        descriptor.HasOptions.Should().BeFalse();
        descriptor.FieldConfigType.Should().Be("time");
    }

    [Theory]
    [InlineData("00:00:00")]
    [InlineData("23:59:59")]
    [InlineData("09:05:00")]
    [InlineData("12:30:45")]
    public void Validate_ShouldSucceed_ForWellFormedZeroPaddedTimes(string time)
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Time };

        var result = CreateHandler().Validate(time, definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(time);
    }

    // R3's own open decision: un-padded single-digit components are ACCEPTED
    // and NORMALISED to the zero-padded canonical form, not rejected.
    [Theory]
    [InlineData("9:5:0", "09:05:00")]
    [InlineData("9:05:00", "09:05:00")]
    [InlineData("09:5:00", "09:05:00")]
    [InlineData("09:05:0", "09:05:00")]
    [InlineData("0:0:0", "00:00:00")]
    public void Validate_NormalisesUnpaddedComponents_ToZeroPaddedCanonicalForm(
        string input,
        string expected
    )
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Time };

        var result = CreateHandler().Validate(input, definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(expected);
    }

    // R3: two clients submitting "9:05:00" and "09:05:00" must converge on
    // the identical stored string -- the canonicalisation guarantee itself.
    [Fact]
    public void Validate_MakesUnpaddedAndPaddedSubmissions_ConvergeOnTheSameStoredString()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Time };
        var handler = CreateHandler();

        var fromUnpadded = handler.Validate("9:05:00", definition);
        var fromPadded = handler.Validate("09:05:00", definition);

        fromUnpadded.IsSuccess.Should().BeTrue();
        fromPadded.IsSuccess.Should().BeTrue();
        fromUnpadded.Value.Should().Be(fromPadded.Value);
    }

    [Theory]
    [InlineData("24:00:00")] // hour out of range
    [InlineData("23:60:00")] // minute out of range
    [InlineData("23:59:60")] // second out of range
    [InlineData("-1:00:00")] // negative hour
    public void Validate_Rejects_OutOfRangeComponents(string time)
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Time,
            Key = "openTime",
        };
        _localizer["customFields.values.timeInvalid", Arg.Any<object>()].Returns("Invalid time");

        var result = CreateHandler().Validate(time, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Theory]
    [InlineData("10:20")] // missing seconds -- not 3 components
    [InlineData("10:20:30:40")] // too many components
    [InlineData("10-20-30")] // wrong separator
    [InlineData("ab:cd:ef")] // non-digit characters
    [InlineData("100:20:30")] // 3-digit hour component
    [InlineData("10::30")] // empty component
    [InlineData("")] // empty string
    public void Validate_Rejects_MalformedGrammar(string time)
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Time,
            Key = "openTime",
        };
        _localizer["customFields.values.timeInvalid", Arg.Any<object>()].Returns("Invalid time");

        var result = CreateHandler().Validate(time, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public void Validate_TrimsSurroundingWhitespace()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Time };

        var result = CreateHandler().Validate("  09:05:00  ", definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("09:05:00");
    }

    [Fact]
    public void Write_ShouldSetTextColumnOnly()
    {
        string? text = null;
        decimal? number = 1;
        bool? boolean = true;
        DateTime? date = DateTime.UtcNow;
        DateOnly? dateOnly = new(2020, 1, 1);
        string? timeZoneId = "sentinel";
        string? longText = "sentinel";
        string? currencyCode = "sentinel";

        CreateHandler()
            .Write(
                "09:05:00",
                new ValueColumnWriter(
                    v => text = v,
                    v => number = v,
                    v => boolean = v,
                    v => date = v,
                    v => dateOnly = v,
                    v => timeZoneId = v,
                    v => longText = v,
                    v => currencyCode = v,
                    _ => { },
                    _ => { }
                )
            );

        text.Should().Be("09:05:00");
        number.Should().BeNull();
        boolean.Should().BeNull();
        date.Should().BeNull();
        dateOnly.Should().BeNull();
        timeZoneId.Should().BeNull();
        longText.Should().BeNull();
        currencyCode.Should().BeNull();
    }

    [Fact]
    public void Project_ShouldReturnTextColumn() =>
        CreateHandler()
            .Project(
                new ValueColumnReader(
                    "09:05:00",
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null
                )
            )
            .Should()
            .Be("09:05:00");

    [Fact]
    public void IsEmpty_ShouldBeTrue_ForNullOrWhitespace()
    {
        var handler = CreateHandler();
        handler.IsEmpty(null).Should().BeTrue();
        handler.IsEmpty("   ").Should().BeTrue();
        handler.IsEmpty("09:05:00").Should().BeFalse();
    }

    [Fact]
    public void Parse_ShouldDelegateToExtractScalar_ForAPlainString()
    {
        var (scalar, wasExtractable) = CreateHandler().Parse("09:05:00");

        wasExtractable.Should().BeTrue();
        scalar.Should().Be("09:05:00");
    }
}
