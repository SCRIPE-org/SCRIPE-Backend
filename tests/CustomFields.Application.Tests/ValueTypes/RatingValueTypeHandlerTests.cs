using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Wave 3.2 Tier B Batch 2 (ruling R2). Mirrors NumberValueTypeHandlerTests'
/// shape for the shared concerns (Descriptor, Write/Project/IsEmpty,
/// TryToDecimal parsing), plus the integer-and-range checks
/// NumberValueTypeHandlerTests has no equivalent of. The 0-vs-"unrated"
/// distinction (R2's own open question) gets a dedicated test pinning that
/// IsEmpty and Validate never conflate the two.
/// </summary>
public sealed class RatingValueTypeHandlerTests
{
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private RatingValueTypeHandler CreateHandler() => new(_localizer);

    [Fact]
    public void Type_ShouldBeRating() =>
        CreateHandler().Type.Should().Be(CustomFieldValueType.Rating);

    [Fact]
    public void Descriptor_ShouldMatchFrontendCatalog()
    {
        var descriptor = CreateHandler().Descriptor;

        descriptor.LabelKey.Should().Be("customField.valueTypes.rating");
        descriptor.BadgeVariant.Should().Be("info");
        descriptor.HasPlaceholder.Should().BeFalse();
        descriptor.HasOptions.Should().BeFalse();
        descriptor.FieldConfigType.Should().Be("slider");
    }

    [Fact]
    public void MaxRating_ShouldBeFive() => RatingValueTypeHandler.MaxRating.Should().Be(5);

    [Fact]
    public void MinRating_ShouldBeOne() => RatingValueTypeHandler.MinRating.Should().Be(1);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData("3")]
    [InlineData("5")]
    public void Validate_ShouldSucceed_ForWholeNumbersOneToFiveInclusive(object input)
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Rating };

        var result = CreateHandler().Validate(input, definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(Convert.ToDecimal(input));
    }

    // R2: a real divergence from Number, which accepts any decimal -- 3.5 is
    // not a valid rating.
    [Theory]
    [InlineData(3.5)]
    [InlineData(1.1)]
    [InlineData(4.99)]
    public void Validate_Rejects_FractionalValues_EvenWithinRange(decimal input)
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Rating,
            Key = "satisfaction",
        };
        _localizer["customFields.values.ratingOutOfRange", Arg.Any<object>()]
            .Returns("Out of range");

        var result = CreateHandler().Validate(input, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.Range);
    }

    // R2's own open question, decided: 0 is INVALID, not "unrated". A
    // submitted 0 (an explicit JSON number/string) reaches Validate (see the
    // paired IsEmpty test below) and is rejected exactly like 6 or -1 would
    // be, never silently accepted as if it meant "no rating given".
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(6)]
    [InlineData(100)]
    public void Validate_Rejects_ZeroAndOutOfRangeWholeNumbers(decimal input)
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Rating,
            Key = "satisfaction",
        };
        _localizer["customFields.values.ratingOutOfRange", Arg.Any<object>()]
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
            ValueType = CustomFieldValueType.Rating,
            Key = "satisfaction",
        };
        _localizer["customFields.values.ratingExpected", Arg.Any<object>()]
            .Returns("Number expected");

        var result = CreateHandler().Validate("not-a-number", definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    // The trap R2 names explicitly: IsEmpty must treat "no rating given"
    // (null/blank) and "rating of zero" (an explicit 0) as DIFFERENT things.
    // Only the former short-circuits before Validate ever runs.
    [Fact]
    public void IsEmpty_TreatsExplicitZero_AsNotEmpty_UnlikeNullOrBlank()
    {
        var handler = CreateHandler();

        handler.IsEmpty(null).Should().BeTrue();
        handler.IsEmpty("   ").Should().BeTrue();
        handler.IsEmpty(0m).Should().BeFalse();
        handler.IsEmpty("0").Should().BeFalse();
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
                4m,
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

        number.Should().Be(4m);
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
                new ValueColumnReader(null, 4m, null, null, null, null, null, null, null, null)
            )
            .Should()
            .Be(4m);

    [Fact]
    public void Parse_ShouldDelegateToExtractScalar_ForAPlainNumber()
    {
        var (scalar, wasExtractable) = CreateHandler().Parse(4m);

        wasExtractable.Should().BeTrue();
        scalar.Should().Be(4m);
    }
}
