using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Wave 3.3 Backend Task B (pre-plan analysis ruling R4). Mirrors
/// PercentValueTypeHandlerTests' shape for the shared concerns (Descriptor,
/// Write/Project/IsEmpty, TryToDecimal parsing), plus the "reject negatives,
/// no upper bound" checks Percent/Rating have no equivalent of -- Duration
/// stores MINUTES in ValueNumber (R4), pinned by
/// <see cref="Validate_StoresTheTypedNumber_AsMinutes"/>.
/// </summary>
public sealed class DurationValueTypeHandlerTests
{
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private DurationValueTypeHandler CreateHandler() => new(_localizer);

    [Fact]
    public void Type_ShouldBeDuration() =>
        CreateHandler().Type.Should().Be(CustomFieldValueType.Duration);

    [Fact]
    public void Descriptor_ShouldMatchFrontendCatalog()
    {
        var descriptor = CreateHandler().Descriptor;

        descriptor.LabelKey.Should().Be("customField.valueTypes.duration");
        descriptor.BadgeVariant.Should().Be("info");
        descriptor.HasPlaceholder.Should().BeTrue();
        descriptor.HasOptions.Should().BeFalse();
        descriptor.FieldConfigType.Should().Be("number");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(90)]
    [InlineData(1.5)]
    [InlineData("45")]
    [InlineData("0")]
    public void Validate_ShouldSucceed_ForNonNegativeNumbers(object input)
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Duration };

        var result = CreateHandler().Validate(input, definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(Convert.ToDecimal(input));
    }

    // R4: the number IS the minutes -- no seconds/ISO-8601 conversion happens
    // anywhere in this handler. A user typing 90 stores 90 (minutes), not
    // 5400 (seconds) and not a duration string.
    [Fact]
    public void Validate_StoresTheTypedNumber_AsMinutes()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Duration };

        var result = CreateHandler().Validate(90m, definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(90m);
    }

    // decimal precision is allowed for sub-minute durations (R4: 1.5 == 90 seconds).
    [Fact]
    public void Validate_AllowsFractionalMinutes()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Duration };

        var result = CreateHandler().Validate(1.5m, definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1.5m);
    }

    // Zero is a legitimate duration (e.g. "no setup buffer"), not an error.
    [Fact]
    public void Validate_Accepts_Zero()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Duration };

        var result = CreateHandler().Validate(0m, definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0m);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(-1)]
    [InlineData(-1000)]
    public void Validate_Rejects_NegativeNumbers(decimal input)
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Duration,
            Key = "setupBuffer",
        };
        _localizer["customFields.values.durationNegative", Arg.Any<object>()]
            .Returns("Must not be negative");

        var result = CreateHandler().Validate(input, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.Range);
    }

    // R4 deliberately has no upper bound -- a very large duration is not rejected.
    [Fact]
    public void Validate_Accepts_ALargeNumber_NoUpperBoundEnforced()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Duration };

        var result = CreateHandler().Validate(1_000_000m, definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1_000_000m);
    }

    [Fact]
    public void Validate_ShouldFail_ForNonNumericString()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Duration,
            Key = "setupBuffer",
        };
        _localizer["customFields.values.durationExpected", Arg.Any<object>()]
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
                90m,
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

        number.Should().Be(90m);
        text.Should().BeNull();
        boolean.Should().BeNull();
        date.Should().BeNull();
        dateOnly.Should().BeNull();
        timeZoneId.Should().BeNull();
        longText.Should().BeNull();
        currencyCode.Should().BeNull();
    }

    [Fact]
    public void Project_ShouldReturnNumberColumn() =>
        CreateHandler()
            .Project(
                new ValueColumnReader(null, 90m, null, null, null, null, null, null, null, null)
            )
            .Should()
            .Be(90m);

    [Fact]
    public void IsEmpty_ShouldBeTrue_ForNullOrWhitespace()
    {
        var handler = CreateHandler();
        handler.IsEmpty(null).Should().BeTrue();
        handler.IsEmpty("   ").Should().BeTrue();
        handler.IsEmpty(0m).Should().BeFalse();
        handler.IsEmpty(90m).Should().BeFalse();
    }

    [Fact]
    public void Parse_ShouldDelegateToExtractScalar_ForAPlainNumber()
    {
        var (scalar, wasExtractable) = CreateHandler().Parse(90m);

        wasExtractable.Should().BeTrue();
        scalar.Should().Be(90m);
    }
}
