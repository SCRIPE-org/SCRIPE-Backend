using AstraFlow.Assertions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using NSubstitute;
using Xunit;

namespace CustomFields.Application.Tests.ValueTypes;

public sealed class NumberValueTypeHandlerTests
{
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private NumberValueTypeHandler CreateHandler() => new(_localizer);

    [Fact]
    public void Type_ShouldBeNumber() =>
        CreateHandler().Type.Should().Be(CustomFieldValueType.Number);

    [Fact]
    public void Descriptor_ShouldMatchFrontendCatalog()
    {
        var descriptor = CreateHandler().Descriptor;

        descriptor.LabelKey.Should().Be("customField.valueTypes.number");
        descriptor.BadgeVariant.Should().Be("info");
        descriptor.HasPlaceholder.Should().BeTrue();
        descriptor.HasOptions.Should().BeFalse();
        descriptor.FieldConfigType.Should().Be("number");
    }

    [Theory]
    [InlineData(12.5)]
    [InlineData(12)]
    [InlineData("12.5")]
    public void Validate_ShouldSucceed_ForNumericScalar(object input)
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Number };

        var result = CreateHandler().Validate(input, definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(Convert.ToDecimal(input));
    }

    [Fact]
    public void Validate_ShouldSucceed_ForDecimalScalar()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Number };

        var result = CreateHandler().Validate(12.5m, definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(12.5m);
    }

    [Fact]
    public void Validate_ShouldFail_ForNonNumericString()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Number, Key = "score" };
        _localizer["customFields.values.numberExpected", Arg.Any<object>()]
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
        // Sentinels for Wave 3.1 Task 2's three new columns -- unchanged since
        // Number's Write does not touch them (R9: "the three unused ones simply go
        // unwritten by the five existing handlers").
        DateOnly? dateOnly = new(2020, 1, 1);
        string? timeZoneId = "sentinel";
        string? longText = "sentinel";
        string? currencyCode = "sentinel";

        CreateHandler()
            .Write(
                12.5m,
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

        number.Should().Be(12.5m);
        text.Should().BeNull();
        boolean.Should().BeNull();
        date.Should().BeNull();
        dateOnly.Should().Be(new DateOnly(2020, 1, 1));
        timeZoneId.Should().Be("sentinel");
        longText.Should().Be("sentinel");
        currencyCode.Should().Be("sentinel");
    }

    [Fact]
    public void Project_ShouldReturnNumberColumn() =>
        CreateHandler()
            .Project(
                new ValueColumnReader(null, 12.5m, null, null, null, null, null, null, null, null)
            )
            .Should()
            .Be(12.5m);

    [Fact]
    public void IsEmpty_ShouldBeTrue_ForNull() => CreateHandler().IsEmpty(null).Should().BeTrue();
}
