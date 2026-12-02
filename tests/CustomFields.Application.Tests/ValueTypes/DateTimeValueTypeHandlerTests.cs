using System.Text.Json;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Wave 3.1 Task 7 (ruling R7). Covers the three decisions this task's brief
/// required to be made and pinned with a test: (1) the zone is REQUIRED once
/// any value is submitted -- see the Validate_Rejects* tests; (2) Parse's
/// wire shape is a JSON object <c>{ "value": ..., "timeZoneId": ... }</c>,
/// not a delegated ExtractScalar call -- see the Parse_* tests; (3) IsEmpty
/// is true only when BOTH pieces are missing -- a half-blank submission
/// (instant with no zone, or zone with no instant) is NOT empty and must
/// reach Validate -- see the IsEmpty_* tests.
///
/// "America/New_York" is used as the valid-zone fixture throughout, the same
/// id Core.Application.Tests/Scheduling/TimeZoneContextTests.cs already
/// proves resolves in this test environment.
/// </summary>
public sealed class DateTimeValueTypeHandlerTests
{
    private const string ValidZoneId = "America/New_York";

    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private DateTimeValueTypeHandler CreateHandler() => new(_localizer);

    [Fact]
    public void Type_ShouldBeDateTime() =>
        CreateHandler().Type.Should().Be(CustomFieldValueType.DateTime);

    [Fact]
    public void Descriptor_ShouldMatchFrontendCatalog()
    {
        var descriptor = CreateHandler().Descriptor;

        descriptor.LabelKey.Should().Be("customField.valueTypes.dateTime");
        descriptor.HasPlaceholder.Should().BeFalse();
        descriptor.HasOptions.Should().BeFalse();
        descriptor.FieldConfigType.Should().Be("datetime");
    }

    // ---- Parse ----------------------------------------------------------

    [Fact]
    public void Parse_ShouldReturnNull_ForNullRaw()
    {
        var (scalar, wasExtractable) = CreateHandler().Parse(null);

        wasExtractable.Should().BeTrue();
        scalar.Should().BeNull();
    }

    [Fact]
    public void Parse_ShouldPassThroughADirectlyConstructedInput_ForInProcessCallers()
    {
        var direct = new DateTimeZoneInput("2026-08-18T10:30:00Z", ValidZoneId);

        var (scalar, wasExtractable) = CreateHandler().Parse(direct);

        wasExtractable.Should().BeTrue();
        scalar.Should().BeSameAs(direct);
    }

    [Fact]
    public void Parse_ShouldExtractValueAndTimeZoneId_FromAJsonObject()
    {
        using var doc = JsonDocument.Parse(
            """{"value":"2026-08-18T10:30:00Z","timeZoneId":"America/New_York"}"""
        );

        var (scalar, wasExtractable) = CreateHandler().Parse(doc.RootElement);

        wasExtractable.Should().BeTrue();
        var input = scalar.Should().BeOfTypeAndWhich<DateTimeZoneInput>().Subject;
        input.Value.Should().Be("2026-08-18T10:30:00Z");
        input.TimeZoneId.Should().Be("America/New_York");
    }

    [Fact]
    public void Parse_ShouldTreatAMissingTimeZoneIdProperty_AsNullZone()
    {
        using var doc = JsonDocument.Parse("""{"value":"2026-08-18T10:30:00Z"}""");

        var (scalar, wasExtractable) = CreateHandler().Parse(doc.RootElement);

        wasExtractable.Should().BeTrue();
        var input = scalar.Should().BeOfTypeAndWhich<DateTimeZoneInput>().Subject;
        input.TimeZoneId.Should().BeNull();
    }

    [Fact]
    public void Parse_ShouldTreatAnExplicitJsonNullTimeZoneId_AsNullZone()
    {
        using var doc = JsonDocument.Parse(
            """{"value":"2026-08-18T10:30:00Z","timeZoneId":null}"""
        );

        var (scalar, wasExtractable) = CreateHandler().Parse(doc.RootElement);

        wasExtractable.Should().BeTrue();
        var input = scalar.Should().BeOfTypeAndWhich<DateTimeZoneInput>().Subject;
        input.TimeZoneId.Should().BeNull();
    }

    [Fact]
    public void Parse_ShouldTreatAMissingValueProperty_AsNullInstant()
    {
        using var doc = JsonDocument.Parse("""{"timeZoneId":"America/New_York"}""");

        var (scalar, wasExtractable) = CreateHandler().Parse(doc.RootElement);

        wasExtractable.Should().BeTrue();
        var input = scalar.Should().BeOfTypeAndWhich<DateTimeZoneInput>().Subject;
        input.Value.Should().BeNull();
        input.TimeZoneId.Should().Be("America/New_York");
    }

    [Fact]
    public void Parse_ShouldReturnNull_ForAJsonNullElement()
    {
        using var doc = JsonDocument.Parse("null");

        var (scalar, wasExtractable) = CreateHandler().Parse(doc.RootElement);

        wasExtractable.Should().BeTrue();
        scalar.Should().BeNull();
    }

    // DateTime has no single-scalar wire shape -- unlike every pre-3.1
    // handler, a bare string/number/bool raw value can never represent a
    // valid DateTime payload, so this must fail closed, not silently
    // coerce into a value-only DateTimeZoneInput.
    [Fact]
    public void Parse_ShouldFail_ForABareJsonStringWithNoEnvelopeObject()
    {
        using var doc = JsonDocument.Parse("\"2026-08-18T10:30:00Z\"");

        var (scalar, wasExtractable) = CreateHandler().Parse(doc.RootElement);

        wasExtractable.Should().BeFalse();
        scalar.Should().BeNull();
    }

    [Fact]
    public void Parse_ShouldFail_WhenTimeZoneIdIsNotAString()
    {
        using var doc = JsonDocument.Parse("""{"value":"2026-08-18T10:30:00Z","timeZoneId":42}""");

        var (scalar, wasExtractable) = CreateHandler().Parse(doc.RootElement);

        wasExtractable.Should().BeFalse();
        scalar.Should().BeNull();
    }

    // The "value" property is unwrapped via ValueTypeParsing.ExtractScalar
    // (reused, not re-implemented) -- an array there fails the exact same
    // way ExtractScalar already fails for every other handler.
    [Fact]
    public void Parse_ShouldFail_WhenValuePropertyIsAnArray()
    {
        using var doc = JsonDocument.Parse("""{"value":[1,2,3],"timeZoneId":"America/New_York"}""");

        var (scalar, wasExtractable) = CreateHandler().Parse(doc.RootElement);

        wasExtractable.Should().BeFalse();
        scalar.Should().BeNull();
    }

    // ---- IsEmpty ----------------------------------------------------------

    [Fact]
    public void IsEmpty_ShouldBeTrue_ForNull() => CreateHandler().IsEmpty(null).Should().BeTrue();

    [Fact]
    public void IsEmpty_ShouldBeTrue_WhenBothValueAndZoneAreMissing() =>
        CreateHandler().IsEmpty(new DateTimeZoneInput(null, null)).Should().BeTrue();

    [Fact]
    public void IsEmpty_ShouldBeTrue_WhenValueIsBlankStringAndZoneIsBlank() =>
        CreateHandler().IsEmpty(new DateTimeZoneInput("   ", "   ")).Should().BeTrue();

    // Decision 3 (this task's report): a HALF-blank submission is never
    // "empty" -- it must reach Validate and be rejected there explicitly,
    // never silently skipped as "nothing to save".
    [Fact]
    public void IsEmpty_ShouldBeFalse_WhenValueIsPresentButZoneIsMissing() =>
        CreateHandler()
            .IsEmpty(new DateTimeZoneInput("2026-08-18T10:30:00Z", null))
            .Should()
            .BeFalse();

    [Fact]
    public void IsEmpty_ShouldBeFalse_WhenZoneIsPresentButValueIsMissing() =>
        CreateHandler().IsEmpty(new DateTimeZoneInput(null, ValidZoneId)).Should().BeFalse();

    // ---- Validate -----------------------------------------------------

    [Fact]
    public void Validate_ShouldSucceed_ForAValidInstantAndZone()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.DateTime };
        var input = new DateTimeZoneInput("2026-08-18T10:30:00Z", ValidZoneId);

        var result = CreateHandler().Validate(input, definition);

        result.IsSuccess.Should().BeTrue();
        var value = result.Value.Should().BeOfTypeAndWhich<DateTimeZoneValue>().Subject;
        value.TimeZoneId.Should().Be(ValidZoneId);
    }

    [Fact]
    public void Validate_ShouldStampUtcKind_OnTheReturnedInstant()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.DateTime };
        var input = new DateTimeZoneInput("2026-08-18T10:30:00Z", ValidZoneId);

        var result = CreateHandler().Validate(input, definition);

        var value = (DateTimeZoneValue)result.Value!;
        value.Value.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public void Validate_ShouldAcceptADateTimeInstant_NotJustAString()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.DateTime };
        var instant = new DateTime(2026, 8, 18, 10, 30, 0, DateTimeKind.Unspecified);
        var input = new DateTimeZoneInput(instant, ValidZoneId);

        var result = CreateHandler().Validate(input, definition);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Validate_Rejects_WhenInstantIsUnparsable()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.DateTime,
            Key = "meetingAt",
        };
        _localizer["customFields.values.dateTimeExpected", Arg.Any<object>()]
            .Returns("Expects a date and time");
        var input = new DateTimeZoneInput("not-a-date", ValidZoneId);

        var result = CreateHandler().Validate(input, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    // Decision 1 (this task's report): the zone is REQUIRED once an instant
    // is submitted -- a DateTime with an instant and no zone must be
    // rejected, not silently treated as a plain UTC timestamp.
    [Fact]
    public void Validate_Rejects_WhenZoneIsMissing_EvenThoughInstantIsValid()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.DateTime,
            Key = "meetingAt",
        };
        var input = new DateTimeZoneInput("2026-08-18T10:30:00Z", null);

        var result = CreateHandler().Validate(input, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidTimezone);
    }

    [Fact]
    public void Validate_Rejects_WhenZoneIsNotARecognizedIanaId()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.DateTime,
            Key = "meetingAt",
        };
        var input = new DateTimeZoneInput("2026-08-18T10:30:00Z", "Not/A_Real_Zone");

        var result = CreateHandler().Validate(input, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidTimezone);
    }

    [Fact]
    public void Validate_Rejects_WhenBothPiecesAreMissing_IfCalledDirectly()
    {
        // IsEmpty is what normally screens this out before Validate is ever
        // called (module-wide rule) -- this test only proves Validate does
        // not misbehave if that invariant is ever violated by a future
        // caller: it must still fail closed, on the instant check first.
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.DateTime,
            Key = "meetingAt",
        };
        var input = new DateTimeZoneInput(null, null);

        var result = CreateHandler().Validate(input, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    // ---- Write ----------------------------------------------------------

    [Fact]
    public void Write_ShouldSetValueDateAndValueTimeZoneId_AndNullEveryOtherColumn()
    {
        string? text = "sentinel";
        decimal? number = 1;
        bool? boolean = true;
        DateTime? date = null;
        DateOnly? dateOnly = new(2020, 1, 1);
        string? timeZoneId = null;
        string? longText = "sentinel";
        string? currencyCode = "sentinel";
        var instant = new DateTime(2026, 8, 18, 10, 30, 0, DateTimeKind.Utc);
        var value = new DateTimeZoneValue(instant, ValidZoneId);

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

        text.Should().BeNull();
        number.Should().BeNull();
        boolean.Should().BeNull();
        date.Should().Be(instant);
        dateOnly.Should().BeNull();
        timeZoneId.Should().Be(ValidZoneId);
        longText.Should().BeNull();
        currencyCode.Should().Be("sentinel");
    }

    [Fact]
    public void Write_ShouldNullValueDateAndValueTimeZoneId_WhenValidatedScalarIsNull()
    {
        DateTime? date = DateTime.UtcNow;
        string? timeZoneId = "sentinel";

        CreateHandler()
            .Write(
                null,
                new ValueColumnWriter(
                    _ => { },
                    _ => { },
                    _ => { },
                    v => date = v,
                    _ => { },
                    v => timeZoneId = v,
                    _ => { },
                    _ => { },
                    _ => { },
                    _ => { }
                )
            );

        date.Should().BeNull();
        timeZoneId.Should().BeNull();
    }

    // ---- Project ----------------------------------------------------------

    [Fact]
    public void Project_ShouldReturnCompositeValue_WhenValueDateIsPopulated()
    {
        var instant = new DateTime(2026, 8, 18, 10, 30, 0, DateTimeKind.Utc);

        var result = CreateHandler()
            .Project(
                new ValueColumnReader(
                    null,
                    null,
                    null,
                    instant,
                    null,
                    ValidZoneId,
                    null,
                    null,
                    null,
                    null
                )
            );

        var value = result.Should().BeOfTypeAndWhich<DateTimeZoneValue>().Subject;
        value.Value.Should().Be(instant);
        value.TimeZoneId.Should().Be(ValidZoneId);
    }

    [Fact]
    public void Project_ShouldReturnNull_WhenValueDateIsNull()
    {
        CreateHandler()
            .Project(
                new ValueColumnReader(null, null, null, null, null, null, null, null, null, null)
            )
            .Should()
            .BeNull();
    }

    // Honesty check (this task's report, Decision 1): Project never
    // synthesizes or hides a mismatch -- it passes both columns through
    // verbatim, so a TimeZoneId of null alongside a populated ValueDate
    // (unreachable via this handler's own Write, but not impossible via a
    // data-integrity bug elsewhere) surfaces as-is rather than being
    // silently coerced into something that looks valid.
    [Fact]
    public void Project_ShouldPassThroughANullTimeZoneId_Verbatim_RatherThanHidingIt()
    {
        var instant = new DateTime(2026, 8, 18, 10, 30, 0, DateTimeKind.Utc);

        var result = CreateHandler()
            .Project(
                new ValueColumnReader(null, null, null, instant, null, null, null, null, null, null)
            );

        var value = result.Should().BeOfTypeAndWhich<DateTimeZoneValue>().Subject;
        value.TimeZoneId.Should().BeNull();
    }
}
