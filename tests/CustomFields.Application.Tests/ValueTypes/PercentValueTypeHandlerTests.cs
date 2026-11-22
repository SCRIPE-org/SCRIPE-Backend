using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Wave 3.2 Tier B Batch 2 (PD-2). Mirrors NumberValueTypeHandlerTests' shape
/// for the shared concerns (Descriptor, Write/Project/IsEmpty, TryToDecimal
/// parsing), plus the 0-100 range checks NumberValueTypeHandlerTests has no
/// equivalent of.
/// </summary>
public sealed class PercentValueTypeHandlerTests
{
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private PercentValueTypeHandler CreateHandler() => new(_localizer);

    [Fact]
    public void Type_ShouldBePercent() =>
        CreateHandler().Type.Should().Be(CustomFieldValueType.Percent);

    [Fact]
    public void Descriptor_ShouldMatchFrontendCatalog()
    {
        var descriptor = CreateHandler().Descriptor;

        descriptor.LabelKey.Should().Be("customField.valueTypes.percent");
        descriptor.BadgeVariant.Should().Be("info");
        descriptor.HasPlaceholder.Should().BeTrue();
        descriptor.HasOptions.Should().BeFalse();
        descriptor.FieldConfigType.Should().Be("number");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    [InlineData(50)]
    [InlineData(33.5)]
    [InlineData("25")]
    [InlineData("0")]
    [InlineData("100")]
    public void Validate_ShouldSucceed_ForNumbersWithinZeroToOneHundredInclusive(object input)
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Percent };

        var result = CreateHandler().Validate(input, definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(Convert.ToDecimal(input));
    }

    // PD-2: a user typing 25 stores 25, not 0.25 -- this is the storage
    // convention's own round-trip proof, pinned at the handler boundary.
    [Fact]
    public void Validate_StoresTheTypedNumber_NotAFraction()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Percent };

        var result = CreateHandler().Validate(25m, definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(25m);
    }

    // Decimals are allowed for Percent (unlike Rating) -- a 33.5% completion
    // rate is meaningful data, not an error.
    [Fact]
    public void Validate_AllowsFractionalPercentages()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Percent };

        var result = CreateHandler().Validate(33.5m, definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(33.5m);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(-1)]
    [InlineData(100.01)]
    [InlineData(101)]
    [InlineData(1000)]
    public void Validate_Rejects_NumbersOutsideZeroToOneHundred(decimal input)
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Percent,
            Key = "completion",
        };
        _localizer["customFields.values.percentOutOfRange", Arg.Any<object>()]
            .Returns("Out of range");

        var result = CreateHandler().Validate(input, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.Range);
    }

    [Fact]
    public void Validate_ShouldFail_ForNonNumericString()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Percent,
            Key = "completion",
        };
        _localizer["customFields.values.percentExpected", Arg.Any<object>()]
            .Returns("Number expected");

        var result = CreateHandler().Validate("not-a-number", definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public void Write_ShouldSetNumberColumnOnly()
    {
        string? text = "x";
        decimal? number = null;
        bool? boolean = true;
        DateTime? date = DateTime.UtcNow;
        DateOnly? dateOnly = new(2020, 1, 1);
        string? timeZoneId = "sentinel";
        string? longText = "sentinel";
        string? currencyCode = "sentinel";

        CreateHandler()
            .Write(
                25m,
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

        number.Should().Be(25m);
        text.Should().BeNull();
        boolean.Should().BeNull();
        date.Should().BeNull();
        dateOnly.Should().BeNull();
        timeZoneId.Should().BeNull();
        longText.Should().BeNull();
        currencyCode.Should().Be("sentinel");
    }

    [Fact]
    public void Project_ShouldReturnNumberColumn() =>
        CreateHandler()
            .Project(
                new ValueColumnReader(null, 25m, null, null, null, null, null, null, null, null)
            )
            .Should()
            .Be(25m);

    [Fact]
    public void IsEmpty_ShouldBeTrue_ForNullOrWhitespace()
    {
        var handler = CreateHandler();
        handler.IsEmpty(null).Should().BeTrue();
        handler.IsEmpty("   ").Should().BeTrue();
        handler.IsEmpty(0m).Should().BeFalse();
        handler.IsEmpty(25m).Should().BeFalse();
    }

    [Fact]
    public void Parse_ShouldDelegateToExtractScalar_ForAPlainNumber()
    {
        var (scalar, wasExtractable) = CreateHandler().Parse(25m);

        wasExtractable.Should().BeTrue();
        scalar.Should().Be(25m);
    }
}
