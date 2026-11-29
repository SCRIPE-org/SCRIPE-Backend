using System.Text.Json;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Wave 3.3 Backend Task A (pre-plan analysis rulings R1/R2). Covers the
/// decisions this task's brief required to be made and pinned with a test:
/// (1) the amount is a plain decimal in ValueNumber, not minor units (R1) --
/// see the Validate_ShouldSucceed* / Write_* tests; (2) Parse's wire shape is
/// a JSON object <c>{ "amount": ..., "currencyCode": ... }</c>, not a
/// delegated ExtractScalar call -- see the Parse_* tests, mirroring
/// DateTimeValueTypeHandlerTests' own shape; (3) IsEmpty is true only when
/// BOTH pieces are missing -- a half-blank submission (amount with no code,
/// or code with no amount) is NOT empty and must reach Validate -- see the
/// IsEmpty_* tests; (4) currency-code validation is shape-only, exactly
/// three uppercase ASCII letters, following
/// CatalogPricing.Domain.PricingEngine.CurrencyPrecision.ValidateCurrencyCode's
/// precedent -- see the Validate_Rejects_*CurrencyCode* tests.
/// </summary>
public sealed class CurrencyValueTypeHandlerTests
{
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private CurrencyValueTypeHandler CreateHandler() => new(_localizer);

    [Fact]
    public void Type_ShouldBeCurrency() =>
        CreateHandler().Type.Should().Be(CustomFieldValueType.Currency);

    [Fact]
    public void Descriptor_ShouldMatchFrontendCatalog()
    {
        var descriptor = CreateHandler().Descriptor;

        descriptor.LabelKey.Should().Be("customField.valueTypes.currency");
        descriptor.BadgeVariant.Should().Be("info");
        descriptor.HasPlaceholder.Should().BeTrue();
        descriptor.HasOptions.Should().BeFalse();
        descriptor.FieldConfigType.Should().Be("number");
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
        var direct = new CurrencyInput(100m, "USD");

        var (scalar, wasExtractable) = CreateHandler().Parse(direct);

        wasExtractable.Should().BeTrue();
        scalar.Should().BeSameAs(direct);
    }

    [Fact]
    public void Parse_ShouldExtractAmountAndCurrencyCode_FromAJsonObject()
    {
        using var doc = JsonDocument.Parse("""{"amount":100.5,"currencyCode":"USD"}""");

        var (scalar, wasExtractable) = CreateHandler().Parse(doc.RootElement);

        wasExtractable.Should().BeTrue();
        var input = scalar.Should().BeOfTypeAndWhich<CurrencyInput>().Subject;
        input.Amount.Should().Be(100.5m);
        input.CurrencyCode.Should().Be("USD");
    }

    [Fact]
    public void Parse_ShouldTreatAMissingCurrencyCodeProperty_AsNullCode()
    {
        using var doc = JsonDocument.Parse("""{"amount":100}""");

        var (scalar, wasExtractable) = CreateHandler().Parse(doc.RootElement);

        wasExtractable.Should().BeTrue();
        var input = scalar.Should().BeOfTypeAndWhich<CurrencyInput>().Subject;
        input.CurrencyCode.Should().BeNull();
    }

    [Fact]
    public void Parse_ShouldTreatAnExplicitJsonNullCurrencyCode_AsNullCode()
    {
        using var doc = JsonDocument.Parse("""{"amount":100,"currencyCode":null}""");

        var (scalar, wasExtractable) = CreateHandler().Parse(doc.RootElement);

        wasExtractable.Should().BeTrue();
        var input = scalar.Should().BeOfTypeAndWhich<CurrencyInput>().Subject;
        input.CurrencyCode.Should().BeNull();
    }

    [Fact]
    public void Parse_ShouldTreatAMissingAmountProperty_AsNullAmount()
    {
        using var doc = JsonDocument.Parse("""{"currencyCode":"USD"}""");

        var (scalar, wasExtractable) = CreateHandler().Parse(doc.RootElement);

        wasExtractable.Should().BeTrue();
        var input = scalar.Should().BeOfTypeAndWhich<CurrencyInput>().Subject;
        input.Amount.Should().BeNull();
        input.CurrencyCode.Should().Be("USD");
    }

    [Fact]
    public void Parse_ShouldReturnNull_ForAJsonNullElement()
    {
        using var doc = JsonDocument.Parse("null");

        var (scalar, wasExtractable) = CreateHandler().Parse(doc.RootElement);

        wasExtractable.Should().BeTrue();
        scalar.Should().BeNull();
    }

    // Currency has no single-scalar wire shape -- a bare string/number raw
    // value can never represent a valid Currency payload, so this must fail
    // closed, not silently coerce into an amount-only CurrencyInput.
    [Fact]
    public void Parse_ShouldFail_ForABareJsonNumberWithNoEnvelopeObject()
    {
        using var doc = JsonDocument.Parse("100");

        var (scalar, wasExtractable) = CreateHandler().Parse(doc.RootElement);

        wasExtractable.Should().BeFalse();
        scalar.Should().BeNull();
    }

    [Fact]
    public void Parse_ShouldFail_WhenCurrencyCodeIsNotAString()
    {
        using var doc = JsonDocument.Parse("""{"amount":100,"currencyCode":42}""");

        var (scalar, wasExtractable) = CreateHandler().Parse(doc.RootElement);

        wasExtractable.Should().BeFalse();
        scalar.Should().BeNull();
    }

    // The "amount" property is unwrapped via ValueTypeParsing.ExtractScalar
    // (reused, not re-implemented) -- an array there fails the exact same
    // way ExtractScalar already fails for every other handler.
    [Fact]
    public void Parse_ShouldFail_WhenAmountPropertyIsAnArray()
    {
        using var doc = JsonDocument.Parse("""{"amount":[1,2,3],"currencyCode":"USD"}""");

        var (scalar, wasExtractable) = CreateHandler().Parse(doc.RootElement);

        wasExtractable.Should().BeFalse();
        scalar.Should().BeNull();
    }

    // ---- IsEmpty ----------------------------------------------------------

    [Fact]
    public void IsEmpty_ShouldBeTrue_ForNull() => CreateHandler().IsEmpty(null).Should().BeTrue();

    [Fact]
    public void IsEmpty_ShouldBeTrue_WhenBothAmountAndCodeAreMissing() =>
        CreateHandler().IsEmpty(new CurrencyInput(null, null)).Should().BeTrue();

    [Fact]
    public void IsEmpty_ShouldBeTrue_WhenAmountIsBlankStringAndCodeIsBlank() =>
        CreateHandler().IsEmpty(new CurrencyInput("   ", "   ")).Should().BeTrue();

    // R2's own reasoning: a HALF-blank submission is never "empty" -- it
    // must reach Validate and be rejected there explicitly, never silently
    // skipped as "nothing to save" (mirrors DateTimeValueTypeHandlerTests'
    // identical decision for its own two-piece value).
    [Fact]
    public void IsEmpty_ShouldBeFalse_WhenAmountIsPresentButCodeIsMissing() =>
        CreateHandler().IsEmpty(new CurrencyInput(100m, null)).Should().BeFalse();

    [Fact]
    public void IsEmpty_ShouldBeFalse_WhenCodeIsPresentButAmountIsMissing() =>
        CreateHandler().IsEmpty(new CurrencyInput(null, "USD")).Should().BeFalse();

    // ---- Validate -----------------------------------------------------

    [Fact]
    public void Validate_ShouldSucceed_ForAValidAmountAndCurrencyCode()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Currency };
        var input = new CurrencyInput(100.5m, "USD");

        var result = CreateHandler().Validate(input, definition);

        result.IsSuccess.Should().BeTrue();
        var value = result.Value.Should().BeOfTypeAndWhich<CurrencyValue>().Subject;
        value.Amount.Should().Be(100.5m);
        value.CurrencyCode.Should().Be("USD");
    }

    // R1: the amount is stored exactly as typed -- not converted to minor
    // units. A user typing 100.50 stores 100.50, not 10050.
    [Fact]
    public void Validate_StoresTheAmountAsAPlainDecimal_NotMinorUnits()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Currency };
        var input = new CurrencyInput("19.99", "EUR");

        var result = CreateHandler().Validate(input, definition);

        result.IsSuccess.Should().BeTrue();
        ((CurrencyValue)result.Value!).Amount.Should().Be(19.99m);
    }

    [Fact]
    public void Validate_ShouldAcceptAStringAmount_ViaTryToDecimal()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Currency };
        var input = new CurrencyInput("42", "GBP");

        var result = CreateHandler().Validate(input, definition);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Validate_Rejects_WhenAmountIsUnparsable()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Currency,
            Key = "price",
        };
        _localizer["customFields.values.currencyAmountExpected", Arg.Any<object>()]
            .Returns("Amount expected");
        var input = new CurrencyInput("not-a-number", "USD");

        var result = CreateHandler().Validate(input, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    // R2: the code is REQUIRED once an amount is submitted -- a Currency
    // with an amount and no code must be rejected, not silently stored
    // without a unit.
    [Fact]
    public void Validate_Rejects_WhenCurrencyCodeIsMissing_EvenThoughAmountIsValid()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Currency,
            Key = "price",
        };
        _localizer["customFields.values.currencyCodeInvalid", Arg.Any<object>()]
            .Returns("Invalid code");
        var input = new CurrencyInput(100m, null);

        var result = CreateHandler().Validate(input, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Theory]
    [InlineData("usd")] // lowercase -- rejected, not normalized (precedent: no case coercion)
    [InlineData("Usd")] // mixed case
    [InlineData("US")] // too short
    [InlineData("USDD")] // too long
    [InlineData("US1")] // contains a digit
    [InlineData(" USD")] // leading whitespace -- not exactly 3 characters
    [InlineData("USD ")] // trailing whitespace
    [InlineData("")] // empty
    [InlineData("   ")] // whitespace only
    public void Validate_Rejects_ShapeInvalidCurrencyCodes(string code)
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Currency,
            Key = "price",
        };
        _localizer["customFields.values.currencyCodeInvalid", Arg.Any<object>()]
            .Returns("Invalid code");
        var input = new CurrencyInput(100m, code);

        var result = CreateHandler().Validate(input, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Theory]
    [InlineData("USD")]
    [InlineData("EGP")]
    [InlineData("JPY")]
    [InlineData("KWD")]
    [InlineData("ZZZ")] // shape-valid but not a real ISO 4217 code -- accepted:
    // no authoritative full ISO list exists in this repo,
    // and R2 rules validation is shape-only.
    public void Validate_Accepts_AnyThreeUppercaseLetterCode(string code)
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Currency };
        var input = new CurrencyInput(1m, code);

        var result = CreateHandler().Validate(input, definition);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Validate_Rejects_WhenBothPiecesAreMissing_IfCalledDirectly()
    {
        // IsEmpty is what normally screens this out before Validate is ever
        // called (module-wide rule) -- this test only proves Validate does
        // not misbehave if that invariant is ever violated by a future
        // caller: it must still fail closed, on the amount check first.
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Currency,
            Key = "price",
        };
        var input = new CurrencyInput(null, null);

        var result = CreateHandler().Validate(input, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    // ---- Write ----------------------------------------------------------

    [Fact]
    public void Write_ShouldSetValueNumberAndValueCurrencyCode_AndNullEveryOtherColumn()
    {
        string? text = "sentinel";
        decimal? number = null;
        bool? boolean = true;
        DateTime? date = DateTime.UtcNow;
        DateOnly? dateOnly = new(2020, 1, 1);
        string? timeZoneId = "sentinel";
        string? longText = "sentinel";
        string? currencyCode = null;
        var value = new CurrencyValue(100.5m, "USD");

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
        number.Should().Be(100.5m);
        boolean.Should().BeNull();
        date.Should().BeNull();
        dateOnly.Should().BeNull();
        timeZoneId.Should().BeNull();
        longText.Should().BeNull();
        currencyCode.Should().Be("USD");
    }

    [Fact]
    public void Write_ShouldNullValueNumberAndValueCurrencyCode_WhenValidatedScalarIsNull()
    {
        decimal? number = 1m;
        string? currencyCode = "sentinel";

        CreateHandler()
            .Write(
                null,
                new ValueColumnWriter(
                    _ => { },
                    v => number = v,
                    _ => { },
                    _ => { },
                    _ => { },
                    _ => { },
                    _ => { },
                    v => currencyCode = v,
                    _ => { },
                    _ => { }
                )
            );

        number.Should().BeNull();
        currencyCode.Should().BeNull();
    }

    // ---- Project ----------------------------------------------------------

    [Fact]
    public void Project_ShouldReturnCompositeValue_WhenValueNumberIsPopulated()
    {
        var result = CreateHandler()
            .Project(
                new ValueColumnReader(null, 100.5m, null, null, null, null, null, "USD", null, null)
            );

        var value = result.Should().BeOfTypeAndWhich<CurrencyValue>().Subject;
        value.Amount.Should().Be(100.5m);
        value.CurrencyCode.Should().Be("USD");
    }

    [Fact]
    public void Project_ShouldReturnNull_WhenValueNumberIsNull()
    {
        CreateHandler()
            .Project(
                new ValueColumnReader(null, null, null, null, null, null, null, "USD", null, null)
            )
            .Should()
            .BeNull();
    }

    // Honesty check (mirrors DateTimeValueTypeHandlerTests' identical test):
    // Project never synthesizes or hides a mismatch -- it passes both
    // columns through verbatim, so a null ValueCurrencyCode alongside a
    // populated ValueNumber (unreachable via this handler's own Write, but
    // not impossible via a data-integrity bug elsewhere) surfaces as-is
    // rather than being silently coerced into something that looks valid.
    [Fact]
    public void Project_ShouldPassThroughANullCurrencyCode_Verbatim_RatherThanHidingIt()
    {
        var result = CreateHandler()
            .Project(
                new ValueColumnReader(null, 100m, null, null, null, null, null, null, null, null)
            );

        var value = result.Should().BeOfTypeAndWhich<CurrencyValue>().Subject;
        value.CurrencyCode.Should().BeNull();
    }
}
