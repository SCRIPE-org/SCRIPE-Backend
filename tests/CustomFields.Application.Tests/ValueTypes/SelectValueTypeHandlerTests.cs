using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

public sealed class SelectValueTypeHandlerTests
{
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private SelectValueTypeHandler CreateHandler() => new(_localizer);

    [Fact]
    public void Type_ShouldBeSelect() =>
        CreateHandler().Type.Should().Be(CustomFieldValueType.Select);

    [Fact]
    public void Descriptor_ShouldMatchFrontendCatalog()
    {
        var descriptor = CreateHandler().Descriptor;

        descriptor.LabelKey.Should().Be("customField.valueTypes.select");
        descriptor.BadgeVariant.Should().Be("default");
        descriptor.HasPlaceholder.Should().BeTrue();
        descriptor.HasOptions.Should().BeTrue();
        descriptor.FieldConfigType.Should().Be("select");
    }

    [Fact]
    public void Validate_ShouldSucceed_ForExactMatchAllowedValue()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Select,
            Options = "Low\nMedium\nHigh",
        };

        var result = CreateHandler().Validate("Medium", definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("Medium");
    }

    [Fact]
    public void Validate_ShouldSucceed_AndTrim_ForLeadingTrailingWhitespace()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Select,
            Options = "Low\nMedium\nHigh",
        };

        var result = CreateHandler().Validate(" Medium ", definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("Medium");
    }

    [Fact]
    public void Validate_ShouldFail_ForValueNotInAllowedList()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Select,
            Key = "priority",
            Options = "Low\nMedium\nHigh",
        };
        _localizer["customFields.values.selectInvalidOption", Arg.Any<object>()]
            .Returns("Invalid option");

        var result = CreateHandler().Validate("Urgent", definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public void Validate_ShouldPreserveCaseSensitivity_RejectingDifferentCasing()
    {
        // Deliberate existing behavior (not a bug): comparison is ordinal, so
        // "medium" is a distinct value from a configured "Medium".
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Select,
            Key = "priority",
            Options = "Low\nMedium\nHigh",
        };
        _localizer["customFields.values.selectInvalidOption", Arg.Any<object>()]
            .Returns("Invalid option");

        var result = CreateHandler().Validate("medium", definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public void Write_ShouldSetTextColumnOnly()
    {
        string? text = null;
        decimal? number = 1;
        bool? boolean = true;
        DateTime? date = DateTime.UtcNow;
        // Sentinels for Wave 3.1 Task 2's three new columns -- unchanged since
        // Select's Write does not touch them (R9: "the three unused ones simply go
        // unwritten by the five existing handlers").
        DateOnly? dateOnly = new(2020, 1, 1);
        string? timeZoneId = "sentinel";
        string? longText = "sentinel";
        string? currencyCode = "sentinel";

        CreateHandler()
            .Write(
                "Medium",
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

        text.Should().Be("Medium");
        number.Should().BeNull();
        boolean.Should().BeNull();
        date.Should().BeNull();
        dateOnly.Should().Be(new DateOnly(2020, 1, 1));
        timeZoneId.Should().Be("sentinel");
        longText.Should().Be("sentinel");
        currencyCode.Should().Be("sentinel");
    }

    [Fact]
    public void Project_ShouldReturnTextColumn() =>
        CreateHandler()
            .Project(
                new ValueColumnReader(
                    "Medium",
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
            .Be("Medium");

    [Fact]
    public void IsEmpty_ShouldBeTrue_ForNull() => CreateHandler().IsEmpty(null).Should().BeTrue();
}
