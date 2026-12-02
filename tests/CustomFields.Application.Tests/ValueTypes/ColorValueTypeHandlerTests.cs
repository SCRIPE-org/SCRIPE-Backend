using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Wave 3.3 Backend Task B (pre-plan analysis ruling R5). Mirrors
/// PhoneValueTypeHandlerTests' shape for the shared concerns (Descriptor,
/// Write/Project/IsEmpty) and its "hand-rolled grammar" approach, plus the
/// lowercase case-canonicalisation Phone has no equivalent of -- pinned
/// directly by <see cref="Validate_NormalisesUppercaseHexDigits_ToLowercase"/>.
/// </summary>
public sealed class ColorValueTypeHandlerTests
{
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private ColorValueTypeHandler CreateHandler() => new(_localizer);

    [Fact]
    public void Type_ShouldBeColor() =>
        CreateHandler().Type.Should().Be(CustomFieldValueType.Color);

    [Fact]
    public void Descriptor_ShouldMatchFrontendCatalog()
    {
        var descriptor = CreateHandler().Descriptor;

        descriptor.LabelKey.Should().Be("customField.valueTypes.color");
        descriptor.BadgeVariant.Should().Be("default");
        descriptor.HasPlaceholder.Should().BeFalse();
        descriptor.HasOptions.Should().BeFalse();
        descriptor.FieldConfigType.Should().Be("color");
    }

    [Theory]
    [InlineData("#abc")]
    [InlineData("#aabbcc")]
    [InlineData("#000000")]
    [InlineData("#ffffff")]
    [InlineData("#f00")]
    public void Validate_ShouldSucceed_ForWellFormedLowercaseHex(string color)
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Color };

        var result = CreateHandler().Validate(color, definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(color);
    }

    // R5's own open decision: case is normalised to lowercase.
    [Theory]
    [InlineData("#ABC", "#abc")]
    [InlineData("#AABBCC", "#aabbcc")]
    [InlineData("#AbC123", "#abc123")]
    [InlineData("#FfF", "#fff")]
    public void Validate_NormalisesUppercaseHexDigits_ToLowercase(string input, string expected)
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Color };

        var result = CreateHandler().Validate(input, definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(expected);
    }

    // R5: two clients submitting "#AABBCC" and "#aabbcc" must converge on
    // the identical stored string -- the canonicalisation guarantee itself.
    [Fact]
    public void Validate_MakesUppercaseAndLowercaseSubmissions_ConvergeOnTheSameStoredString()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Color };
        var handler = CreateHandler();

        var fromUppercase = handler.Validate("#AABBCC", definition);
        var fromLowercase = handler.Validate("#aabbcc", definition);

        fromUppercase.IsSuccess.Should().BeTrue();
        fromLowercase.IsSuccess.Should().BeTrue();
        fromUppercase.Value.Should().Be(fromLowercase.Value);
    }

    // R5: the 3-digit shorthand is accepted as its own distinct legal shape,
    // never expanded to the 6-digit equivalent.
    [Fact]
    public void Validate_DoesNotExpandTheThreeDigitShorthand_ToSixDigits()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Color };

        var result = CreateHandler().Validate("#abc", definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("#abc");
        result.Value.Should().NotBe("#aabbcc");
    }

    [Theory]
    [InlineData("abc")] // missing leading '#'
    [InlineData("#ab")] // 2 hex digits -- not 3 or 6
    [InlineData("#abcd")] // 4 hex digits -- not 3 or 6
    [InlineData("#abcde")] // 5 hex digits -- not 3 or 6
    [InlineData("#abcdefg")] // 7 hex digits -- not 3 or 6
    [InlineData("#gggggg")] // out-of-range hex characters
    [InlineData("##abc")] // doubled '#'
    [InlineData("#")] // '#' with nothing after it
    [InlineData("")] // empty string
    [InlineData("red")] // a CSS named colour, not hex
    public void Validate_Rejects_MalformedGrammar(string color)
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Color,
            Key = "brandColor",
        };
        _localizer["customFields.values.colorInvalid", Arg.Any<object>()].Returns("Invalid color");

        var result = CreateHandler().Validate(color, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public void Validate_TrimsSurroundingWhitespace()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Color };

        var result = CreateHandler().Validate("  #abc  ", definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("#abc");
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
                "#aabbcc",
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

        text.Should().Be("#aabbcc");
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
                    "#aabbcc",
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
            .Be("#aabbcc");

    [Fact]
    public void IsEmpty_ShouldBeTrue_ForNullOrWhitespace()
    {
        var handler = CreateHandler();
        handler.IsEmpty(null).Should().BeTrue();
        handler.IsEmpty("   ").Should().BeTrue();
        handler.IsEmpty("#aabbcc").Should().BeFalse();
    }

    [Fact]
    public void Parse_ShouldDelegateToExtractScalar_ForAPlainString()
    {
        var (scalar, wasExtractable) = CreateHandler().Parse("#aabbcc");

        wasExtractable.Should().BeTrue();
        scalar.Should().Be("#aabbcc");
    }
}
