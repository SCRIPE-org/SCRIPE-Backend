using AstraFlow.Assertions;
using Core.Application.DataExchange;

namespace Core.Application.Tests.DataExchange;

public sealed class SpreadsheetValueNormalizerEnterpriseTests
{
    [Theory]
    [InlineData("N/A", true)]
    [InlineData("n/a", true)]
    [InlineData("#N/A", true)]
    [InlineData("NA", true)]
    [InlineData("null", true)]
    [InlineData("NULL", true)]
    [InlineData("nil", true)]
    [InlineData("none", true)]
    [InlineData("-", true)]
    [InlineData("—", true)]
    [InlineData("–", true)]
    [InlineData("--", true)]
    [InlineData("غير متاح", true)]
    [InlineData("غَيْرُ   مُتَاح", true)]
    [InlineData("لا يوجد", true)]
    [InlineData("\u200B  N/A \u00A0", true)]
    [InlineData("-42", false)]
    [InlineData("0", false)]
    [InlineData("Not Null", false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData(null, false)]
    public void IsNullPlaceholder_DetectsEnglishArabicAndDashSentinelsOnly(
        string? raw,
        bool expected
    )
    {
        SpreadsheetValueNormalizer.IsNullPlaceholder(raw).Should().Be(expected);
    }

    [Fact]
    public void NormalizeArabicText_StripsTashkeelAndTatweelAndOptionallyNormalizesLetters()
    {
        const string input = "مُـحَـمَّـدْ أَحْمَدُ إِبْرَاهِيم آدَم عَـلِـى";

        var diacriticsStripped = SpreadsheetValueNormalizer.NormalizeArabicText(
            input,
            stripDiacritics: true,
            normalizeLetters: false
        );
        diacriticsStripped.Should().Be("محمد أحمد إبراهيم آدم على");

        var lettersNormalized = SpreadsheetValueNormalizer.NormalizeArabicText(
            input,
            stripDiacritics: true,
            normalizeLetters: true
        );
        lettersNormalized.Should().Be("محمد احمد ابراهيم ادم علي");
    }

    [Fact]
    public void NormalizeArabicText_PreservesTaMarbutaAndIsIdempotent()
    {
        const string input = "مَدْرَسَةُ الْقَاهِرَةِ";
        var once = SpreadsheetValueNormalizer.NormalizeArabicText(
            input,
            stripDiacritics: true,
            normalizeLetters: true
        );
        var twice = SpreadsheetValueNormalizer.NormalizeArabicText(
            once,
            stripDiacritics: true,
            normalizeLetters: true
        );

        once.Should().Be("مدرسة القاهرة");
        twice.Should().Be(once);
    }

    [Fact]
    public void ApplyTransform_CleansNfkcNbspZeroWidthBidiAndCollapsesWhitespace()
    {
        const string messy = "\uFEFF\u202E\u200B  ﬁrst\u00A0\u00A0\t   \u200Cse\u2060cond   \u202C";

        var result = SpreadsheetValueNormalizer.ApplyTransform(
            messy,
            new DataExchangeTransformRule(CaseMode: "title")
        );

        result.Should().Be("First Second");
    }

    [Theory]
    [InlineData("'+201001234567", "+201001234567")]
    [InlineData("'-42.5", "-42.5")]
    [InlineData("'+SUM(A1:A2)", "'+SUM(A1:A2)")]
    [InlineData("'=1+1", "'=1+1")]
    [InlineData("N/A", null)]
    [InlineData("—", null)]
    [InlineData("غير متاح", null)]
    [InlineData("لا يوجد", null)]
    public void ApplyTransform_HandlesFormulasAndNullCanonicalizationSafely(
        string? raw,
        string? expected
    )
    {
        var result = SpreadsheetValueNormalizer.ApplyTransform(raw, transform: null);
        result.Should().Be(expected);
    }

    [Fact]
    public void ApplyTransform_SupportsCaseModesAndDefaultValueFallback()
    {
        var lower = SpreadsheetValueNormalizer.ApplyTransform(
            "  AL AHLY SC  ",
            new DataExchangeTransformRule(CaseMode: "lower")
        );
        var upper = SpreadsheetValueNormalizer.ApplyTransform(
            "  al ahly sc  ",
            new DataExchangeTransformRule(CaseMode: "upper")
        );
        var title = SpreadsheetValueNormalizer.ApplyTransform(
            "  AHMED   HASSAN  ",
            new DataExchangeTransformRule(CaseMode: "title")
        );
        var sentence = SpreadsheetValueNormalizer.ApplyTransform(
            "  HELLO WORLD. this IS a TEST! check site.com  ",
            new DataExchangeTransformRule(CaseMode: "sentence")
        );
        var fallbackFromNullToken = SpreadsheetValueNormalizer.ApplyTransform(
            "غير متاح",
            new DataExchangeTransformRule(DefaultValue: "PENDING", CaseMode: "lower")
        );
        var keepPlaceholderWhenDisabled = SpreadsheetValueNormalizer.ApplyTransform(
            "N/A",
            new DataExchangeTransformRule(CanonicalizeNullTokens: false)
        );

        lower.Should().Be("al ahly sc");
        upper.Should().Be("AL AHLY SC");
        title.Should().Be("Ahmed Hassan");
        sentence.Should().Be("Hello world. This is a test! Check site.com");
        fallbackFromNullToken.Should().Be("pending");
        keepPlaceholderWhenDisabled.Should().Be("N/A");
    }

    [Theory]
    [InlineData("SAR 1,250.50", 1250.50)]
    [InlineData("1,250.50 ر.س", 1250.50)]
    [InlineData("١٬٢٥٠٫٥٠ ج.م", 1250.50)]
    [InlineData("AED 500", 500)]
    [InlineData("500 د.إ", 500)]
    [InlineData("USD 9,999.99", 9999.99)]
    [InlineData("$1,250.50", 1250.50)]
    [InlineData("-$1,250.50", -1250.50)]
    [InlineData("EUR 1.250,50", 1250.50)]
    [InlineData("€ 1.250,50", 1250.50)]
    [InlineData("GBP 99.95", 99.95)]
    [InlineData("£ 99.95", 99.95)]
    [InlineData("(1,250.50)", -1250.50)]
    [InlineData("($1,250.50)", -1250.50)]
    [InlineData("SAR (1,250.50)", -1250.50)]
    [InlineData("15.5%", 15.5)]
    [InlineData("0,125", 0.125)]
    [InlineData("12,50", 12.50)]
    [InlineData("1 250.50", 1250.50)]
    [InlineData("1 250,50", 1250.50)]
    public void TryParseDecimalStrict_HandlesMenaCurrencyAccountingAndEuropeanFormats(
        string raw,
        double expected
    )
    {
        var ok = SpreadsheetValueNormalizer.TryParseDecimalStrict(raw, rule: null, out var actual);

        ok.Should().BeTrue();
        actual.Should().Be((decimal)expected);
    }

    [Theory]
    [InlineData("12A")]
    [InlineData("ABC")]
    [InlineData("100USDX")]
    [InlineData("SARAH 100")]
    [InlineData("2.01E+11")]
    [InlineData("SAR 2.01E+11")]
    [InlineData("=1+1")]
    [InlineData("'=1+1")]
    [InlineData("+SUM(1,2)")]
    [InlineData("(-100)")]
    [InlineData("--100")]
    [InlineData("(100")]
    [InlineData("12 34")]
    [InlineData("1.2.3")]
    public void TryParseDecimalStrict_RejectsFormulasScientificNotationAndMalformedText(string raw)
    {
        var ok = SpreadsheetValueNormalizer.TryParseDecimalStrict(raw, rule: null, out _);
        ok.Should().BeFalse();
    }

    [Fact]
    public void TryParseDecimalStrict_RespectsRuleDisablingFlags()
    {
        var noCurrencyRule = new DataExchangeTransformRule(StripCurrencyAndGrouping: false);
        var noAccountingRule = new DataExchangeTransformRule(ConvertAccountingNegatives: false);

        SpreadsheetValueNormalizer
            .TryParseDecimalStrict("SAR 1,250.50", noCurrencyRule, out _)
            .Should()
            .BeFalse();
        SpreadsheetValueNormalizer
            .TryParseDecimalStrict("1,250.50", noCurrencyRule, out _)
            .Should()
            .BeFalse();
        SpreadsheetValueNormalizer
            .TryParseDecimalStrict("1250.50", noCurrencyRule, out var plain)
            .Should()
            .BeTrue();
        plain.Should().Be(1250.50m);

        SpreadsheetValueNormalizer
            .TryParseDecimalStrict("(1,250.50)", noAccountingRule, out _)
            .Should()
            .BeFalse();
    }

    [Theory]
    [InlineData("SAR 1,500", true, 1500L)]
    [InlineData("(1,500)", true, -1500L)]
    [InlineData("١٬٥٠٠", true, 1500L)]
    [InlineData("1 500 000", true, 1500000L)]
    [InlineData("12.5", false, 0L)]
    [InlineData("12,50", false, 0L)]
    [InlineData("1.250", false, 0L)]
    [InlineData("2.01E+11", false, 0L)]
    [InlineData("=1+1", false, 0L)]
    public void TryParseInt64Strict_ValidatesWithTransformRulesWithoutCoercingDecimals(
        string raw,
        bool expectedOk,
        long expectedVal
    )
    {
        var ok = SpreadsheetValueNormalizer.TryParseInt64Strict(raw, rule: null, out var actual);

        ok.Should().Be(expectedOk);
        actual.Should().Be(expectedVal);
    }

    [Theory]
    [InlineData("on", true, true)]
    [InlineData("OFF", true, false)]
    [InlineData("Active", true, true)]
    [InlineData("inactive", true, false)]
    [InlineData("ENABLED", true, true)]
    [InlineData("disabled", true, false)]
    [InlineData("مُفَعَّل", true, true)]
    [InlineData("غير   مفعل", true, false)]
    [InlineData("نعم", true, true)]
    [InlineData("لا", true, false)]
    [InlineData("١", true, true)]
    [InlineData("٠", true, false)]
    [InlineData("maybe", false, false)]
    public void TryParseBooleanStrict_SupportsExpandedEnglishAndArabicTokens(
        string raw,
        bool expectedOk,
        bool expectedVal
    )
    {
        var ok = SpreadsheetValueNormalizer.TryParseBooleanStrict(raw, out var actual);

        ok.Should().Be(expectedOk);
        actual.Should().Be(expectedVal);
    }

    [Theory]
    [InlineData("٠١٠٠ ١٢٣ ٤٥٦٧", "+20", "+201001234567")]
    [InlineData("0100-123-4567", "+20", "+201001234567")]
    [InlineData("100 123 4567", "+20", "+201001234567")]
    [InlineData("201001234567", "+20", "+201001234567")]
    [InlineData("0020 100 123 4567", "+966", "+201001234567")]
    [InlineData("(+971) 50-123-4567", "+20", "+971501234567")]
    [InlineData("'+201001234567", "+20", "+201001234567")]
    [InlineData("tel:+966 50 123 4567", null, "+966501234567")]
    [InlineData("050 123 4567", "966", "+966501234567")]
    [InlineData("501234567", "+966", "+966501234567")]
    [InlineData("0100 123 4567", null, "01001234567")]
    public void NormalizePhoneNumber_ConvertsToCanonicalE164AndPreservesExplicitCountryCodes(
        string raw,
        string? defaultDialCode,
        string expected
    )
    {
        var actual = SpreadsheetValueNormalizer.NormalizePhoneNumber(raw, defaultDialCode);
        actual.Should().Be(expected);
        SpreadsheetValueNormalizer
            .NormalizePhoneNumber(actual, defaultDialCode)
            .Should()
            .Be(expected);
    }

    [Theory]
    [InlineData("mailto:Ahmed.Ali@CLUB.COM?subject=Trial", "Ahmed.Ali@club.com")]
    [InlineData("Ahmed Hassan <Ahmed.Hassan@AlAhly.EG>", "Ahmed.Hassan@alahly.eg")]
    [InlineData("  <Admin@SCRIPE.IO>  ", "Admin@scripe.io")]
    [InlineData("Coach@Example.COM", "Coach@example.com")]
    public void NormalizeEmailAddress_StripsMailtoDisplayNameAndLowercasesDomain(
        string raw,
        string expected
    )
    {
        var actual = SpreadsheetValueNormalizer.NormalizeEmailAddress(raw);
        actual.Should().Be(expected);
        SpreadsheetValueNormalizer.NormalizeEmailAddress(actual).Should().Be(expected);
    }

    [Fact]
    public void SplitAndDeduplicateMultiValues_PreservesOrderAndDeduplicatesCaseInsensitively()
    {
        var items = SpreadsheetValueNormalizer.SplitAndDeduplicateMultiValues(
            " Midfielder ; striker ; ;  MIDFIELDER  ;  Winger\u00A0\u00A0Left ; winger left ",
            ";"
        );

        items.Should().Equal("Midfielder", "striker", "Winger Left");
    }

    [Theory]
    [InlineData("Qualified-Hot_Lead", "qualifiedhotlead")]
    [InlineData("  Qualified Hot Lead  ", "qualifiedhotlead")]
    [InlineData("in_progress", "inprogress")]
    [InlineData("مُؤَهَّل - أَوَّل", "مؤهلاول")]
    [InlineData("مؤهل_أول", "مؤهلاول")]
    public void NormalizeTokenKey_ProducesSeparatorInsensitiveKeys(string raw, string expected)
    {
        var actual = SpreadsheetValueNormalizer.NormalizeTokenKey(raw);
        actual.Should().Be(expected);
        SpreadsheetValueNormalizer.NormalizeTokenKey(actual).Should().Be(expected);
    }

    [Fact]
    public void TryParseDateTimeUtcStrict_SupportsMenaMonthNamesAndIanaWindowsTimeZones()
    {
        SpreadsheetValueNormalizer
            .TryParseDateTimeUtcStrict(
                "2026-05-10 12:00:00",
                null,
                "Asia/Riyadh",
                out var riyadhUtc
            )
            .Should()
            .BeTrue();
        riyadhUtc.Kind.Should().Be(DateTimeKind.Utc);
        riyadhUtc.Should().Be(new DateTime(2026, 5, 10, 9, 0, 0, DateTimeKind.Utc));

        SpreadsheetValueNormalizer
            .TryParseDateTimeUtcStrict(
                "10-May-2026 12:00",
                null,
                "Asia/Riyadh",
                out var monthNameUtc
            )
            .Should()
            .BeTrue();
        monthNameUtc.Should().Be(new DateTime(2026, 5, 10, 9, 0, 0, DateTimeKind.Utc));

        SpreadsheetValueNormalizer
            .TryParseDateTimeUtcStrict("May 10, 2026", null, "UTC", out var usMonthUtc)
            .Should()
            .BeTrue();
        usMonthUtc.Should().Be(new DateTime(2026, 5, 10, 0, 0, 0, DateTimeKind.Utc));

        SpreadsheetValueNormalizer
            .TryParseDateTimeUtcStrict(
                "10/05/2026 12:00",
                "dd/MM/yyyy HH:mm",
                "Africa/Cairo",
                out var ianaCairoUtc
            )
            .Should()
            .BeTrue();
        SpreadsheetValueNormalizer
            .TryParseDateTimeUtcStrict(
                "10/05/2026 12:00",
                "dd/MM/yyyy HH:mm",
                "Egypt Standard Time",
                out var winCairoUtc
            )
            .Should()
            .BeTrue();
        ianaCairoUtc.Should().Be(winCairoUtc);
        ianaCairoUtc.Kind.Should().Be(DateTimeKind.Utc);

        SpreadsheetValueNormalizer
            .TryParseDateTimeUtcStrict("2026-05-10T14:30:00+03:00", null, "UTC", out var offsetUtc)
            .Should()
            .BeTrue();
        offsetUtc.Should().Be(new DateTime(2026, 5, 10, 11, 30, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void TryParseDateTimeUtcStrict_WallClockIsoWithoutOffset_HonorsSourceTimeZoneRegardlessOfHostTimeZone()
    {
        SpreadsheetValueNormalizer
            .TryParseDateTimeUtcStrict(
                "2026-05-10 12:00:00",
                null,
                "Asia/Riyadh",
                out var riyadhUtc
            )
            .Should()
            .BeTrue();
        riyadhUtc.Kind.Should().Be(DateTimeKind.Utc);
        riyadhUtc.Should().Be(new DateTime(2026, 5, 10, 9, 0, 0, DateTimeKind.Utc));

        SpreadsheetValueNormalizer
            .TryParseDateTimeUtcStrict(
                "2026-05-10 12:00:00",
                null,
                "America/New_York",
                out var nyWallUtc
            )
            .Should()
            .BeTrue();
        nyWallUtc.Kind.Should().Be(DateTimeKind.Utc);
        nyWallUtc.Should().Be(new DateTime(2026, 5, 10, 16, 0, 0, DateTimeKind.Utc));

        SpreadsheetValueNormalizer
            .TryParseDateTimeUtcStrict(
                "2026-05-10T12:00:00",
                null,
                "America/New_York",
                out var nyIsoWallUtc
            )
            .Should()
            .BeTrue();
        nyIsoWallUtc.Kind.Should().Be(DateTimeKind.Utc);
        nyIsoWallUtc.Should().Be(new DateTime(2026, 5, 10, 16, 0, 0, DateTimeKind.Utc));

        SpreadsheetValueNormalizer
            .TryParseDateTimeUtcStrict(
                "2026-05-10T12:00:00.500",
                null,
                "Asia/Riyadh",
                out var riyadhMsUtc
            )
            .Should()
            .BeTrue();
        riyadhMsUtc.Kind.Should().Be(DateTimeKind.Utc);
        riyadhMsUtc.Should().Be(new DateTime(2026, 5, 10, 9, 0, 0, 500, DateTimeKind.Utc));

        SpreadsheetValueNormalizer
            .TryParseDateTimeUtcStrict(
                "2026-05-10T12:00:00",
                "yyyy-MM-ddTHH:mm:ssK",
                "America/New_York",
                out var explicitKWallUtc
            )
            .Should()
            .BeTrue();
        explicitKWallUtc.Kind.Should().Be(DateTimeKind.Utc);
        explicitKWallUtc.Should().Be(new DateTime(2026, 5, 10, 16, 0, 0, DateTimeKind.Utc));

        SpreadsheetValueNormalizer
            .TryParseDateTimeUtcStrict(
                "2026-05-10T12:00:00+03:00",
                "yyyy-MM-ddTHH:mm:ssK",
                "America/New_York",
                out var explicitKWithOffsetUtc
            )
            .Should()
            .BeTrue();
        explicitKWithOffsetUtc.Kind.Should().Be(DateTimeKind.Utc);
        explicitKWithOffsetUtc.Should().Be(new DateTime(2026, 5, 10, 9, 0, 0, DateTimeKind.Utc));

        SpreadsheetValueNormalizer
            .TryParseDateTimeUtcStrict(
                "2026-05-10 12:00:00+02:00",
                null,
                "America/New_York",
                out var spaceOffsetUtc
            )
            .Should()
            .BeTrue();
        spaceOffsetUtc.Kind.Should().Be(DateTimeKind.Utc);
        spaceOffsetUtc.Should().Be(new DateTime(2026, 5, 10, 10, 0, 0, DateTimeKind.Utc));

        SpreadsheetValueNormalizer
            .TryParseDateTimeUtcStrict(
                "2026-05-10T12:00:00Z",
                null,
                "America/New_York",
                out var zuluUtc
            )
            .Should()
            .BeTrue();
        zuluUtc.Kind.Should().Be(DateTimeKind.Utc);
        zuluUtc.Should().Be(new DateTime(2026, 5, 10, 12, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void ApplyTransform_IsIdempotentAcrossReapplication()
    {
        var rule = new DataExchangeTransformRule(
            Trim: true,
            CanonicalizeNullTokens: true,
            CollapseWhitespace: true,
            NormalizeUnicodeCompatibility: true,
            StripArabicDiacritics: true,
            NormalizeArabicLetters: true,
            CaseMode: "title"
        );

        const string sample = "\u202E  أَحْـمَـد\u00A0\u00A0   \u200Bإِبْرَاهِيم   ";
        var once = SpreadsheetValueNormalizer.ApplyTransform(sample, rule);
        var twice = SpreadsheetValueNormalizer.ApplyTransform(once, rule);

        once.Should().Be("احمد ابراهيم");
        twice.Should().Be(once);
    }
}
