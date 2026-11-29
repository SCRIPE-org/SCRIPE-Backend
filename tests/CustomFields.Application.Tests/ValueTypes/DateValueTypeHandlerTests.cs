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
    public void Type_ShouldBeDate() => CreateHandler().Type.Should().Be(CustomFieldValueType.Date);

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
    public void Write_ShouldSetDateOnlyColumn_AndClearValueDate()
    {
        // Wave 3.1 Task 6 (ruling R6): Date now owns ValueDateOnly, not
        // ValueDate. ValueDate is DateTime's column now (Task 7) -- a fresh
        // Date write always nulls it, same "exactly one Value* column
        // populated per row" invariant every other Wave 3.1 handler enforces
        // explicitly (see LongTextValueTypeHandlerTests's own Write test).
        string? text = "x";
        decimal? number = 1;
        bool? boolean = true;
        DateTime? date = new(2020, 1, 1);
        DateOnly? dateOnly = null;
        string? timeZoneId = "sentinel";
        string? longText = "sentinel";
        string? currencyCode = "sentinel";
        var value = new DateTime(2026, 8, 17, 0, 0, 0, DateTimeKind.Utc);

        CreateHandler()
            .Write(
                value,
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

        dateOnly.Should().Be(new DateOnly(2026, 8, 17));
        text.Should().BeNull();
        number.Should().BeNull();
        boolean.Should().BeNull();
        date.Should().BeNull();
        timeZoneId.Should().BeNull();
        longText.Should().BeNull();
        currencyCode.Should().Be("sentinel");
    }

    [Fact]
    public void Write_ShouldSetDateOnlyColumnToNull_WhenValidatedScalarIsNull()
    {
        // Defensive parity with the pre-Task-6 `as DateTime?` cast this
        // replaced: Write must not throw when called with a null validated
        // scalar (e.g. a field being cleared).
        DateOnly? dateOnly = new(2020, 1, 1);

        CreateHandler()
            .Write(
                null,
                new ValueColumnWriter(
                    _ => { },
                    _ => { },
                    _ => { },
                    _ => { },
                    v => dateOnly = v,
                    _ => { },
                    _ => { },
                    _ => { },
                    _ => { },
                    _ => { }
                )
            );

        dateOnly.Should().BeNull();
    }

    [Fact]
    public void Project_ShouldPreferValueDateOnly_WhenBothColumnsArePopulated()
    {
        // Wave 3.1 Task 6: once a row has been converted (or written fresh),
        // ValueDateOnly is authoritative -- ValueDate may still carry old
        // residue (R6: "do not clear it") but must not be consulted once
        // ValueDateOnly is set.
        var residue = new DateTime(1999, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var trueDate = new DateOnly(2026, 8, 17);

        CreateHandler()
            .Project(
                new ValueColumnReader(
                    null,
                    null,
                    null,
                    residue,
                    trueDate,
                    null,
                    null,
                    null,
                    null,
                    null
                )
            )
            .Should()
            .Be(trueDate);
    }

    [Fact]
    public void Project_ShouldFallBackToValueDate_AndComputeTheSameCalendarDate_WhenValueDateOnlyIsNull()
    {
        // THE transition-window test (ruling R6, task brief's explicit
        // demand): a pre-Task-6 row has ValueDate populated and
        // ValueDateOnly still null until MoveDateValuesToDateOnlyCommand has
        // run against this environment. Reading ValueDateOnly alone would
        // make this value read back as null -- silent data disappearance.
        // The fallback must return a real DateOnly (not the raw DateTime),
        // computed with the SAME Y/M/D-only rule
        // MoveDateValuesToDateOnlyCommandHandler uses, so a value read now
        // and the same value read after the command has run are
        // byte-identical.
        var residue = new DateTime(2026, 8, 17, 23, 30, 0, DateTimeKind.Utc);

        var result = CreateHandler()
            .Project(
                new ValueColumnReader(null, null, null, residue, null, null, null, null, null, null)
            );

        result.Should().BeOfType<DateOnly>();
        result.Should().Be(new DateOnly(2026, 8, 17));
    }

    [Fact]
    public void Project_ShouldReturnNull_WhenBothColumnsAreNull() =>
        CreateHandler()
            .Project(
                new ValueColumnReader(null, null, null, null, null, null, null, null, null, null)
            )
            .Should()
            .BeNull();

    [Fact]
    public void IsEmpty_ShouldBeTrue_ForNull() => CreateHandler().IsEmpty(null).Should().BeTrue();
}
