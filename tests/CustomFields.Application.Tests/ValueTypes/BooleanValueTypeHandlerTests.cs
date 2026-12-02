using AstraFlow.Assertions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using NSubstitute;
using Xunit;

namespace CustomFields.Application.Tests.ValueTypes;

public sealed class BooleanValueTypeHandlerTests
{
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private BooleanValueTypeHandler CreateHandler() => new(_localizer);

    [Fact]
    public void Type_ShouldBeBoolean() =>
        CreateHandler().Type.Should().Be(CustomFieldValueType.Boolean);

    [Fact]
    public void Descriptor_ShouldMatchFrontendCatalog()
    {
        var descriptor = CreateHandler().Descriptor;

        descriptor.LabelKey.Should().Be("customField.valueTypes.boolean");
        descriptor.BadgeVariant.Should().Be("success");
        descriptor.HasPlaceholder.Should().BeFalse();
        descriptor.HasOptions.Should().BeFalse();
        descriptor.FieldConfigType.Should().Be("switch");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData("true")]
    [InlineData("false")]
    [InlineData("True")]
    [InlineData("False")]
    public void Validate_ShouldSucceed_ForBooleanScalar(object input)
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Boolean };

        var result = CreateHandler().Validate(input, definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(input is string s ? bool.Parse(s) : (bool)input);
    }

    [Fact]
    public void Validate_ShouldFail_ForNonBooleanString()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Boolean,
            Key = "isActive",
        };
        _localizer["customFields.values.booleanExpected", Arg.Any<object>()]
            .Returns("Boolean expected");

        var result = CreateHandler().Validate("not-a-boolean", definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public void Write_ShouldSetBooleanColumnOnly()
    {
        string? text = "x";
        decimal? number = 1m;
        bool? boolean = false;
        DateTime? date = DateTime.UtcNow;
        // Sentinels for Wave 3.1 Task 2's three new columns -- unchanged since
        // Boolean's Write does not touch them (R9: "the three unused ones simply go
        // unwritten by the five existing handlers").
        DateOnly? dateOnly = new(2020, 1, 1);
        string? timeZoneId = "sentinel";
        string? longText = "sentinel";
        string? currencyCode = "sentinel";

        CreateHandler()
            .Write(
                true,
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

        boolean.Should().Be(true);
        text.Should().BeNull();
        number.Should().BeNull();
        date.Should().BeNull();
        dateOnly.Should().Be(new DateOnly(2020, 1, 1));
        timeZoneId.Should().Be("sentinel");
        longText.Should().Be("sentinel");
        currencyCode.Should().Be("sentinel");
    }

    [Fact]
    public void Project_ShouldReturnBooleanColumn() =>
        CreateHandler()
            .Project(
                new ValueColumnReader(null, null, true, null, null, null, null, null, null, null)
            )
            .Should()
            .Be(true);

    [Fact]
    public void IsEmpty_ShouldBeTrue_ForNull() => CreateHandler().IsEmpty(null).Should().BeTrue();

    [Fact]
    public void IsEmpty_ShouldBeTrue_ForWhitespaceString() =>
        CreateHandler().IsEmpty("   ").Should().BeTrue();

    [Fact]
    public void IsEmpty_ShouldBeFalse_ForBooleanValue() =>
        CreateHandler().IsEmpty(true).Should().BeFalse();
}
