using Core.Application.DataExchange;

namespace DataTransfer.Application.Tests;

public sealed class SpreadsheetValueNormalizerTests
{
    [Theory]
    [InlineData("٠١٢٣٤٥٦٧٨٩", "0123456789")]
    [InlineData("۰۱۲۳۴۵۶۷۸۹", "0123456789")]
    [InlineData("+٢٠١٠٠١٢٣٤٥٦٧", "+201001234567")]
    [InlineData("١٢٣٫٤٥", "123.45")]
    [InlineData("١٬٢٣٤٫٥٠", "1,234.50")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void NormalizeDigits_ConvertsEasternAndExtendedArabicIndicDigits(
        string? input,
        string expected
    )
    {
        SpreadsheetValueNormalizer.NormalizeDigits(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("42", true, 42L)]
    [InlineData("١٢٣٤٥", true, 12345L)]
    [InlineData("۱۲۳", true, 123L)]
    [InlineData("-1,500", true, -1500L)]
    [InlineData("ABC", false, 0L)]
    [InlineData("12A", false, 0L)]
    [InlineData("2.01E+11", false, 0L)]
    [InlineData("12.5", false, 0L)]
    [InlineData(null, false, 0L)]
    public void TryParseInt64Strict_ValidatesStrictlyWithoutAsciiCoercion(
        string? raw,
        bool expectedSuccess,
        long expectedValue
    )
    {
        var ok = SpreadsheetValueNormalizer.TryParseInt64Strict(raw, out var value);

        ok.Should().Be(expectedSuccess);
        value.Should().Be(expectedValue);
    }

    [Theory]
    [InlineData("123.45", true, 123.45)]
    [InlineData("١٢٣٫٤٥", true, 123.45)]
    [InlineData("-1,250.75", true, -1250.75)]
    [InlineData("ABC", false, 0)]
    [InlineData("12A", false, 0)]
    [InlineData("2.01E+11", false, 0)]
    [InlineData(" ", false, 0)]
    public void TryParseDecimalStrict_ValidatesStrictlyWithoutScientificOrAsciiCoercion(
        string? raw,
        bool expectedSuccess,
        double expectedDouble
    )
    {
        var ok = SpreadsheetValueNormalizer.TryParseDecimalStrict(raw, out var value);

        ok.Should().Be(expectedSuccess);
        value.Should().Be((decimal)expectedDouble);
    }

    [Theory]
    [InlineData("'+201001234567", null, "+201001234567")]
    [InlineData("'-42.5", null, "-42.5")]
    [InlineData("'+SUM(A1:A2)", null, "'+SUM(A1:A2)")]
    [InlineData("'=1+1", null, "'=1+1")]
    [InlineData("  \u202Eahmed  ", null, "ahmed")]
    public void ApplyTransform_UnescapesSignedNumericsOnlyAndPreservesFormulaNeutralization(
        string raw,
        DataExchangeTransformRule? rule,
        string? expected
    )
    {
        var result = SpreadsheetValueNormalizer.ApplyTransform(raw, rule);
        result.Should().Be(expected);
    }

    [Fact]
    public void ApplyTransform_RespectsDefaultValueAndCasingRules()
    {
        var withDefault = SpreadsheetValueNormalizer.ApplyTransform(
            "   ",
            new DataExchangeTransformRule(DefaultValue: "ACTIVE", Lowercase: true)
        );
        withDefault.Should().Be("active");

        var upper = SpreadsheetValueNormalizer.ApplyTransform(
            "egy",
            new DataExchangeTransformRule(Uppercase: true)
        );
        upper.Should().Be("EGY");
    }

    [Theory]
    [InlineData("true", true, true)]
    [InlineData("YES", true, true)]
    [InlineData("y", true, true)]
    [InlineData("1", true, true)]
    [InlineData("نعم", true, true)]
    [InlineData("صح", true, true)]
    [InlineData("false", true, false)]
    [InlineData("NO", true, false)]
    [InlineData("n", true, false)]
    [InlineData("0", true, false)]
    [InlineData("لا", true, false)]
    [InlineData("خطأ", true, false)]
    [InlineData("maybe", false, false)]
    [InlineData("", false, false)]
    public void TryParseBooleanStrict_RecognizesEnglishAndArabicTokens(
        string raw,
        bool expectedOk,
        bool expectedVal
    )
    {
        var ok = SpreadsheetValueNormalizer.TryParseBooleanStrict(raw, out var value);

        ok.Should().Be(expectedOk);
        value.Should().Be(expectedVal);
    }

    [Fact]
    public void TryParseDateTimeUtcStrict_ParsesIsoExplicitFormatAndExcelSerial()
    {
        var okIso = SpreadsheetValueNormalizer.TryParseDateTimeUtcStrict(
            "2026-05-10T14:30:00Z",
            null,
            null,
            out var isoUtc
        );
        okIso.Should().BeTrue();
        isoUtc.Kind.Should().Be(DateTimeKind.Utc);
        isoUtc.Should().Be(new DateTime(2026, 5, 10, 14, 30, 0, DateTimeKind.Utc));

        var okExplicit = SpreadsheetValueNormalizer.TryParseDateTimeUtcStrict(
            "١٠/٠٥/٢٠٢٦ ١٢:٠٠",
            "dd/MM/yyyy HH:mm",
            "Egypt Standard Time",
            out var cairoUtc
        );
        okExplicit.Should().BeTrue();
        cairoUtc.Kind.Should().Be(DateTimeKind.Utc);
        cairoUtc.Year.Should().Be(2026);
        cairoUtc.Month.Should().Be(5);
        cairoUtc.Day.Should().Be(10);

        var okSerial = SpreadsheetValueNormalizer.TryParseDateTimeUtcStrict(
            "46000",
            null,
            null,
            out var serialUtc
        );
        okSerial.Should().BeTrue();
        serialUtc.Kind.Should().Be(DateTimeKind.Utc);

        var bad = SpreadsheetValueNormalizer.TryParseDateTimeUtcStrict(
            "not-a-date",
            null,
            null,
            out _
        );
        bad.Should().BeFalse();
    }

    [Theory]
    [InlineData("_RowNumber", true)]
    [InlineData("_ErrorCode", true)]
    [InlineData("_ErrorColumn", true)]
    [InlineData("_ErrorMessage", true)]
    [InlineData("_CascadeParentRef", true)]
    [InlineData(" _CustomDiag", true)]
    [InlineData("Email", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsDiagnosticHeader_IdentifiesUnderscorePrefixedMetadataColumns(
        string? header,
        bool expected
    )
    {
        SpreadsheetValueNormalizer.IsDiagnosticHeader(header).Should().Be(expected);
    }

    [Theory]
    [InlineData("REDACTED", true)]
    [InlineData("[REDACTED]", true)]
    [InlineData("MASKED", true)]
    [InlineData("[MASKED]", true)]
    [InlineData("•••••", true)]
    [InlineData("***", true)]
    [InlineData("XXXX", true)]
    [InlineData("**", false)]
    [InlineData("Real Value", false)]
    [InlineData(null, false)]
    public void LooksLikeMaskedSentinel_DetectsRedactedSentinelsOnly(
        string? value,
        bool expected
    )
    {
        SpreadsheetValueNormalizer.LooksLikeMaskedSentinel(value).Should().Be(expected);
    }
}
