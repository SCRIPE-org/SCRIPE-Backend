using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

public sealed class DateValueTypeHandlerTests
{
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private DateValueTypeHandler CreateHandler() => new(_localizer);

    [Fact]
    public void Type_ShouldBeDate() =>
        CreateHandler().Type.Should().Be(CustomFieldValueType.Date);

    [Fact]
    public void Descriptor_ShouldMatchFrontendCatalog()
    {
        var descriptor = CreateHandler().Descriptor;

        descriptor.LabelKey.Should().Be("customField.valueTypes.date");
        descriptor.BadgeVariant.Should().Be("warning");
        descriptor.HasPlaceholder.Should().BeFalse();
        descriptor.HasOptions.Should().BeFalse();
        descriptor.FieldConfigType.Should().Be("date");
    }

    [Fact]
    public void Validate_ShouldSucceed_AndStampUtcKind_ForDateOnlyStringWithNoTimezone()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Date };

        var result = CreateHandler().Validate("2026-08-17", definition);

        result.IsSuccess.Should().BeTrue();
        ((DateTime)result.Value!).Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public void Validate_ShouldFail_ForUnparseableString()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Date, Key = "dob" };
        _localizer["customFields.values.dateExpected", Arg.Any<object>()].Returns("Date expected");

        var result = CreateHandler().Validate("not-a-date", definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public void Write_ShouldSetDateColumnOnly()
    {
        string? text = "x"; decimal? number = 1; bool? boolean = true; DateTime? date = null;
        var value = new DateTime(2026, 8, 17, 0, 0, 0, DateTimeKind.Utc);
        // Sentinels for Wave 3.1 Task 2's three new columns -- unchanged since
        // (this) Date handler's Write does not touch them yet (R9: "the three
        // unused ones simply go unwritten by the five existing handlers"; Task 6
        // is what later rewires Date onto ValueDateOnly).
        DateOnly? dateOnly = new(2020, 1, 1); string? timeZoneId = "sentinel"; string? longText = "sentinel";

        CreateHandler().Write(value, new ValueColumnWriter(
            v => text = v, v => number = v, v => boolean = v, v => date = v,
            v => dateOnly = v, v => timeZoneId = v, v => longText = v));

        date.Should().Be(value);
        text.Should().BeNull();
        number.Should().BeNull();
        boolean.Should().BeNull();
        dateOnly.Should().Be(new DateOnly(2020, 1, 1));
        timeZoneId.Should().Be("sentinel");
        longText.Should().Be("sentinel");
    }

    [Fact]
    public void Project_ShouldReturnDateColumn()
    {
        var value = new DateTime(2026, 8, 17, 0, 0, 0, DateTimeKind.Utc);
        CreateHandler().Project(new ValueColumnReader(null, null, null, value, null, null, null))
            .Should().Be(value);
    }

    [Fact]
    public void IsEmpty_ShouldBeTrue_ForNull() => CreateHandler().IsEmpty(null).Should().BeTrue();
}
