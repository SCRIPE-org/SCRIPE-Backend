using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Wave 3.1 Task 5 (ruling R8). Mirrors TextValueTypeHandlerTests' shape for
/// the shared concerns (Descriptor, the length-cap Validate boundary,
/// Write/Project/IsEmpty) but carries none of Text's ValidatorKind dispatch
/// tests -- R8.4: LongText carries no ValidatorKind this wave.
/// </summary>
public sealed class LongTextValueTypeHandlerTests
{
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private LongTextValueTypeHandler CreateHandler() => new(_localizer);

    [Fact]
    public void Type_ShouldBeLongText() =>
        CreateHandler().Type.Should().Be(CustomFieldValueType.LongText);

    [Fact]
    public void Descriptor_ShouldMatchFrontendCatalog()
    {
        var descriptor = CreateHandler().Descriptor;

        descriptor.LabelKey.Should().Be("customField.valueTypes.longText");
        descriptor.BadgeVariant.Should().Be("secondary");
        descriptor.HasPlaceholder.Should().BeTrue();
        descriptor.HasOptions.Should().BeFalse();
        descriptor.FieldConfigType.Should().Be("textarea");
    }

    [Fact]
    public void Validate_ShouldSucceed_ForAnyNonNullScalar()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.LongText };

        var result = CreateHandler().Validate("hello", definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("hello");
    }

    // Exactly at the bound: must pass. Off-by-one here is the whole risk --
    // same reasoning as TextValueTypeHandlerTests' own 4000-character test.
    [Fact]
    public void Validate_Accepts_AStringOfExactly10000Characters()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.LongText };
        var value = new string('a', 10_000);

        var result = CreateHandler().Validate(value, definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(value);
    }

    // One over: must return a validation Error, not throw, not pass through.
    [Fact]
    public void Validate_Rejects_AStringOf10001Characters()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.LongText,
            Key = "notes",
        };
        _localizer["customFields.values.longTextTooLong", Arg.Any<object>()].Returns("Too long");
        var value = new string('a', 10_001);

        var result = CreateHandler().Validate(value, definition);

        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public void Validate_Rejection_CarriesTheFieldKey_AndTheMaxLengthErrorCode()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.LongText,
            Key = "notes",
        };
        _localizer["customFields.values.longTextTooLong", Arg.Any<object>()].Returns("Too long");
        var value = new string('a', 10_001);

        var result = CreateHandler().Validate(value, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.MaxLength);
        _ = _localizer.Received(1)[
            "customFields.values.longTextTooLong",
            Arg.Is<object>(a =>
                (string)a.GetType().GetProperty("key")!.GetValue(a)! == "notes"
                && (int)a.GetType().GetProperty("max")!.GetValue(a)! == 10_000
            )
        ];
    }

    // Unlike Text (which never touches the two other Wave 3.1 columns),
    // LongText's Write explicitly nulls every column it does not own --
    // including ValueDateOnly/ValueTimeZoneId -- so this test asserts all
    // seven, with no sentinel-survives-untouched case.
    [Fact]
    public void Write_ShouldSetLongTextColumnOnly()
    {
        string? text = "sentinel";
        decimal? number = 1;
        bool? boolean = true;
        DateTime? date = DateTime.UtcNow;
        DateOnly? dateOnly = new(2020, 1, 1);
        string? timeZoneId = "sentinel";
        string? longText = null;
        string? currencyCode = "sentinel";

        CreateHandler()
            .Write(
                "a long note",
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

        text.Should().BeNull();
        number.Should().BeNull();
        boolean.Should().BeNull();
        date.Should().BeNull();
        dateOnly.Should().BeNull();
        timeZoneId.Should().BeNull();
        longText.Should().Be("a long note");
        currencyCode.Should().Be("sentinel");
    }

    [Fact]
    public void Project_ShouldReturnLongTextColumn()
    {
        CreateHandler()
            .Project(
                new ValueColumnReader(
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    "a long note",
                    null,
                    null,
                    null
                )
            )
            .Should()
            .Be("a long note");
    }

    [Fact]
    public void IsEmpty_ShouldBeTrue_ForNullOrWhitespace()
    {
        var handler = CreateHandler();
        handler.IsEmpty(null).Should().BeTrue();
        handler.IsEmpty("   ").Should().BeTrue();
        handler.IsEmpty("x").Should().BeFalse();
    }

    [Fact]
    public void Parse_ShouldDelegateToExtractScalar_ForAPlainString()
    {
        var (scalar, wasExtractable) = CreateHandler().Parse("hello");

        wasExtractable.Should().BeTrue();
        scalar.Should().Be("hello");
    }
}
