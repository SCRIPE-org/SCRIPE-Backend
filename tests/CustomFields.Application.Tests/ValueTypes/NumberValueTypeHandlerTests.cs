using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using FluentAssertions;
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
        _localizer["customFields.values.numberExpected", Arg.Any<object>()].Returns("Number expected");

        var result = CreateHandler().Validate("not-a-number", definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public void Write_ShouldSetNumberColumnOnly()
    {
        string? text = "x"; decimal? number = null; bool? boolean = true; DateTime? date = DateTime.UtcNow;

        CreateHandler().Write(12.5m, v => text = v, v => number = v, v => boolean = v, v => date = v);

        number.Should().Be(12.5m);
        text.Should().BeNull();
        boolean.Should().BeNull();
        date.Should().BeNull();
    }

    [Fact]
    public void Project_ShouldReturnNumberColumn() =>
        CreateHandler().Project(null, 12.5m, null, null).Should().Be(12.5m);

    [Fact]
    public void IsEmpty_ShouldBeTrue_ForNull() => CreateHandler().IsEmpty(null).Should().BeTrue();
}
