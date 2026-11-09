using System.Text.RegularExpressions;
using CustomFields.Application.ValueTypes;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Wave 2 Step 2.5 Task 3 (SwiftBic), extended by Task 4 (Iban, Imei). Pins
/// the guardrail properties TextValueTypeHandler's harness depends on but
/// that TextValueTypeHandlerTests cannot itself exercise through Validate:
/// each preset's own per-kind cap makes a genuine RegexMatchTimeoutException
/// unreachable end-to-end (there is no input, up to and including the cap
/// itself, that drives these anchored, bounded-quantifier, lookaround-free
/// patterns anywhere near a 100ms match -- see IbanPattern's own doc comment
/// in ValidatorPresets.cs for why Task 4 re-checked and did not overturn that
/// conclusion with a longer pattern). Instead this file asserts the wiring
/// directly on the pattern objects, and -- for Iban and Imei specifically --
/// the checksum functions, since a pattern-only implementation would wrongly
/// accept a shape-valid value with a wrong check digit (see each preset's
/// "AShapeValidExampleWithWrong..." test below, the case that actually
/// proves the checksum is real).
/// </summary>
public sealed class ValidatorPresetsTests
{
    [Fact]
    public void MatchTimeout_IsOneHundredMilliseconds_NotInfinite()
    {
        ValidatorPresets.MatchTimeout.Should().Be(TimeSpan.FromMilliseconds(100));
        ValidatorPresets.MatchTimeout.Should().NotBe(Regex.InfiniteMatchTimeout);
    }

    // TRAP 11: RegexMatchTimeoutException is thrown ONLY when the timeout was
    // supplied to the Regex constructor (or a static overload) -- a
    // CancellationToken cannot interrupt a running Regex.Match. Asserted on the
    // compiled pattern object itself, not just on the shared MatchTimeout
    // constant, so a future preset that forgets to pass it at its OWN
    // construction site fails this exact shape of assertion instead of shipping
    // a silent infinite-timeout pattern.
    [Fact]
    public void SwiftBicPattern_HasTheTimeoutWiredAtConstruction()
    {
        ValidatorPresets.SwiftBicPattern.MatchTimeout.Should().Be(ValidatorPresets.MatchTimeout);
        ValidatorPresets.SwiftBicPattern.MatchTimeout.Should().NotBe(Regex.InfiniteMatchTimeout);
    }

    // TRAP 10 / fact sheet §4.3: RegexOptions.NonBacktracking forbids
    // lookarounds/backreferences that other presets this table will host (IBAN,
    // postal codes) legitimately need. An incompatible pattern throws
    // ArgumentException at static-field init -- an opaque HTTP 500 on every
    // custom-field save. This class deliberately never uses it, on any pattern.
    [Fact]
    public void SwiftBicPattern_DoesNotUseNonBacktracking() =>
        ValidatorPresets
            .SwiftBicPattern.Options.HasFlag(RegexOptions.NonBacktracking)
            .Should()
            .BeFalse();

    [Fact]
    public void SwiftBicPattern_UsesTheHouseOptionSet() =>
        ValidatorPresets
            .SwiftBicPattern.Options.Should()
            .Be(
                RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture
            );

    [Theory]
    [InlineData("DEUTDEFF")] // 8 chars: institution(4) + country(2) + location(2)
    [InlineData("DEUTDEFF500")] // 11 chars: + branch(3)
    public void SwiftBicPattern_MatchesValidCodes(string code) =>
        ValidatorPresets.SwiftBicPattern.IsMatch(code).Should().BeTrue();

    [Theory]
    [InlineData("1EUTDEFF")] // digit where the institution/country letters must be
    [InlineData("DEUTDE")] // missing the 2-char location code
    [InlineData("deutdeff")] // lower-case -- not case-normalized, matched as submitted
    [InlineData("DEUTDEFF1")] // 9 chars -- neither valid length (8 or 11)
    public void SwiftBicPattern_RejectsMalformedCodes(string code) =>
        ValidatorPresets.SwiftBicPattern.IsMatch(code).Should().BeFalse();

    [Fact]
    public void SwiftBicMaxLength_MatchesTheIso9362Ceiling() =>
        ValidatorPresets.SwiftBicMaxLength.Should().Be(11);

    // ──────────────────────────────────────────────
    //  Wave 2 Step 2.5 Task 4 -- Iban (ISO 13616 shape + mod-97 checksum).
    // ──────────────────────────────────────────────

    [Fact]
    public void IbanPattern_HasTheTimeoutWiredAtConstruction()
    {
        ValidatorPresets.IbanPattern.MatchTimeout.Should().Be(ValidatorPresets.MatchTimeout);
        ValidatorPresets.IbanPattern.MatchTimeout.Should().NotBe(Regex.InfiniteMatchTimeout);
    }

    [Fact]
    public void IbanPattern_DoesNotUseNonBacktracking() =>
        ValidatorPresets
            .IbanPattern.Options.HasFlag(RegexOptions.NonBacktracking)
            .Should()
            .BeFalse();

    [Fact]
    public void IbanPattern_UsesTheHouseOptionSet() =>
        ValidatorPresets
            .IbanPattern.Options.Should()
            .Be(
                RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture
            );

    [Fact]
    public void IbanMaxLength_MatchesTheIso13616Ceiling() =>
        ValidatorPresets.IbanMaxLength.Should().Be(34);

    // A real published example: the Deutsche Bundesbank's own canonical
    // sample IBAN, quoted verbatim across ISO 13616 documentation and
    // Wikipedia's IBAN article. Both the shape pattern AND the mod-97
    // checksum must accept it.
    [Fact]
    public void Iban_APublishedValidExample_MatchesShapeAndChecksum()
    {
        const string iban = "DE89370400440532013000";

        ValidatorPresets.IbanPattern.IsMatch(iban).Should().BeTrue();
        ValidatorPresets.IsValidIbanChecksum(iban).Should().BeTrue();
    }

    // Same UK example structure, a second independent published-format
    // sanity check that this isn't a German-only accident.
    [Fact]
    public void Iban_ASecondPublishedValidExample_MatchesShapeAndChecksum()
    {
        const string iban = "GB29NWBK60161331926819";

        ValidatorPresets.IbanPattern.IsMatch(iban).Should().BeTrue();
        ValidatorPresets.IsValidIbanChecksum(iban).Should().BeTrue();
    }

    // THE case a pattern-only implementation would wrongly accept: same
    // length, same alphanumeric shape as the valid example above (check
    // digits 89 -> 88), so IbanPattern alone matches it -- only the mod-97
    // checksum catches the wrong check digit.
    [Fact]
    public void Iban_AShapeValidExampleWithWrongCheckDigits_FailsOnlyTheChecksum()
    {
        const string iban = "DE88370400440532013000";

        ValidatorPresets.IbanPattern.IsMatch(iban).Should().BeTrue();
        ValidatorPresets.IsValidIbanChecksum(iban).Should().BeFalse();
    }

    // Shape-invalid: only 7 characters after the country+check-digit prefix,
    // short of IbanPattern's 11-character minimum -- rejected before any
    // checksum would even be attempted.
    [Theory]
    [InlineData("DE891234567")] // BBAN portion too short (7 chars, needs >= 11)
    [InlineData("de89370400440532013000")] // lower-case -- not case-normalized, matched as submitted
    [InlineData("D389370400440532013000")] // digit where the 2nd country letter must be
    public void IbanPattern_RejectsShapeInvalidExamples(string value) =>
        ValidatorPresets.IbanPattern.IsMatch(value).Should().BeFalse();

    // ──────────────────────────────────────────────
    //  Wave 2 Step 2.5 Task 4 -- Imei (15-digit shape + Luhn checksum).
    // ──────────────────────────────────────────────

    [Fact]
    public void ImeiPattern_HasTheTimeoutWiredAtConstruction()
    {
        ValidatorPresets.ImeiPattern.MatchTimeout.Should().Be(ValidatorPresets.MatchTimeout);
        ValidatorPresets.ImeiPattern.MatchTimeout.Should().NotBe(Regex.InfiniteMatchTimeout);
    }

    [Fact]
    public void ImeiPattern_DoesNotUseNonBacktracking() =>
        ValidatorPresets
            .ImeiPattern.Options.HasFlag(RegexOptions.NonBacktracking)
            .Should()
            .BeFalse();

    [Fact]
    public void ImeiPattern_UsesTheHouseOptionSet() =>
        ValidatorPresets
            .ImeiPattern.Options.Should()
            .Be(
                RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture
            );

    [Fact]
    public void ImeiMaxLength_MatchesTheThreeGppFixedLength() =>
        ValidatorPresets.ImeiMaxLength.Should().Be(15);

    // A real published example: Wikipedia's own worked example for the Luhn
    // algorithm article uses this exact IMEI (49015420323751, check digit 8)
    // to demonstrate the checksum. Both the shape pattern AND Luhn must
    // accept it.
    [Fact]
    public void Imei_APublishedValidExample_MatchesShapeAndChecksum()
    {
        const string imei = "490154203237518";

        ValidatorPresets.ImeiPattern.IsMatch(imei).Should().BeTrue();
        ValidatorPresets.IsValidImeiChecksum(imei).Should().BeTrue();
    }

    // THE case a pattern-only implementation would wrongly accept: same
    // 15-digit shape as the valid example above (check digit 8 -> 9), so
    // ImeiPattern alone matches it -- only Luhn catches the wrong check digit.
    [Fact]
    public void Imei_AShapeValidExampleWithWrongCheckDigit_FailsOnlyTheChecksum()
    {
        const string imei = "490154203237519";

        ValidatorPresets.ImeiPattern.IsMatch(imei).Should().BeTrue();
        ValidatorPresets.IsValidImeiChecksum(imei).Should().BeFalse();
    }

    // Shape-invalid: one digit short of the fixed 15-digit length -- rejected
    // before any checksum would even be attempted.
    [Theory]
    [InlineData("49015420323751")] // 14 digits, one short
    [InlineData("4901542032375180")] // 16 digits, one too many
    [InlineData("49015420323751X")] // a letter where only digits are allowed
    public void ImeiPattern_RejectsShapeInvalidExamples(string value) =>
        ValidatorPresets.ImeiPattern.IsMatch(value).Should().BeFalse();

    // ──────────────────────────────────────────────
    //  Wave 2 Step 2.5 Task 5 -- VehiclePlate (ruling R11: deliberately
    //  permissive, no jurisdiction format, no checksum).
    // ──────────────────────────────────────────────

    [Fact]
    public void VehiclePlatePattern_HasTheTimeoutWiredAtConstruction()
    {
        ValidatorPresets
            .VehiclePlatePattern.MatchTimeout.Should()
            .Be(ValidatorPresets.MatchTimeout);
        ValidatorPresets
            .VehiclePlatePattern.MatchTimeout.Should()
            .NotBe(Regex.InfiniteMatchTimeout);
    }

    [Fact]
    public void VehiclePlatePattern_DoesNotUseNonBacktracking() =>
        ValidatorPresets
            .VehiclePlatePattern.Options.HasFlag(RegexOptions.NonBacktracking)
            .Should()
            .BeFalse();

    [Fact]
    public void VehiclePlateMaxLength_MatchesR11sStatedCeiling() =>
        ValidatorPresets.VehiclePlateMaxLength.Should().Be(15);

    [Theory]
    [InlineData("AB")] // 2 chars -- the lower bound
    [InlineData("ABC-1234")] // hyphen separator, mixed letters/digits
    [InlineData("abc 1234")] // lower-case and a space -- case-insensitive, space allowed
    [InlineData("123456789012345")] // 15 chars -- the upper bound
    public void VehiclePlatePattern_AcceptsThePermissiveShape(string value) =>
        ValidatorPresets.VehiclePlatePattern.IsMatch(value).Should().BeTrue();

    [Theory]
    [InlineData("A")] // 1 char -- below the 2-char minimum
    [InlineData("1234567890123456")] // 16 chars -- over the 15-char maximum
    [InlineData("AB#1234")] // '#' is outside the permitted alphanumeric+space+hyphen set
    [InlineData("")] // empty -- never reaches Validate in production (IsEmpty gate), pinned here anyway
    public void VehiclePlatePattern_RejectsOutOfShapeExamples(string value) =>
        ValidatorPresets.VehiclePlatePattern.IsMatch(value).Should().BeFalse();

    // ──────────────────────────────────────────────
    //  Wave 2 Step 2.5 Task 5 -- EgyptianNationalId (14 digits, structure
    //  only). No published checksum exists for digit 14 -- see the
    //  preset's own doc comment for the sourcing behind that conclusion.
    // ──────────────────────────────────────────────

    [Fact]
    public void EgyptianNationalIdPattern_HasTheTimeoutWiredAtConstruction()
    {
        ValidatorPresets
            .EgyptianNationalIdPattern.MatchTimeout.Should()
            .Be(ValidatorPresets.MatchTimeout);
        ValidatorPresets
            .EgyptianNationalIdPattern.MatchTimeout.Should()
            .NotBe(Regex.InfiniteMatchTimeout);
    }

    [Fact]
    public void EgyptianNationalIdPattern_DoesNotUseNonBacktracking() =>
        ValidatorPresets
            .EgyptianNationalIdPattern.Options.HasFlag(RegexOptions.NonBacktracking)
            .Should()
            .BeFalse();

    [Fact]
    public void EgyptianNationalIdMaxLength_MatchesTheFixedFormatLength() =>
        ValidatorPresets.EgyptianNationalIdMaxLength.Should().Be(14);

    // A constructed example (no official published test vector exists for
    // this format, unlike IBAN's Bundesbank sample) that follows the
    // documented structure exactly: century digit 2 (born 1900s), YYMMDD =
    // 900515 (15 May 1990), governorate 01, serial 1234, trailing digit 5
    // (an unverified check digit under this preset's own structure-only
    // design -- see EgyptianNationalIdPattern's doc comment).
    [Fact]
    public void EgyptianNationalIdPattern_AcceptsAStructurallyValidExample() =>
        ValidatorPresets.EgyptianNationalIdPattern.IsMatch("29005150112345").Should().BeTrue();

    [Theory]
    [InlineData("59005150112345")] // century digit '5' -- neither 2 nor 3
    [InlineData("29013150112345")] // month '13' -- no such month
    [InlineData("29005321112345")] // day '32' -- no such day
    [InlineData("2900515011234")] // 13 digits, one short of the fixed 14
    public void EgyptianNationalIdPattern_RejectsStructurallyInvalidExamples(string value) =>
        ValidatorPresets.EgyptianNationalIdPattern.IsMatch(value).Should().BeFalse();

    // ──────────────────────────────────────────────
    //  Wave 2 Step 2.5 Task 5 -- SaudiNationalId (10 digits, structure +
    //  a real Luhn-family checksum -- confirmed against multiple
    //  independent sources, see the preset's own doc comment).
    // ──────────────────────────────────────────────

    [Fact]
    public void SaudiNationalIdPattern_HasTheTimeoutWiredAtConstruction()
    {
        ValidatorPresets
            .SaudiNationalIdPattern.MatchTimeout.Should()
            .Be(ValidatorPresets.MatchTimeout);
        ValidatorPresets
            .SaudiNationalIdPattern.MatchTimeout.Should()
            .NotBe(Regex.InfiniteMatchTimeout);
    }

    [Fact]
    public void SaudiNationalIdPattern_DoesNotUseNonBacktracking() =>
        ValidatorPresets
            .SaudiNationalIdPattern.Options.HasFlag(RegexOptions.NonBacktracking)
            .Should()
            .BeFalse();

    [Fact]
    public void SaudiNationalIdMaxLength_MatchesTheFixedFormatLength() =>
        ValidatorPresets.SaudiNationalIdMaxLength.Should().Be(10);

    // A constructed example (hand-derived to satisfy the checksum -- see
    // this task's report for the digit-by-digit derivation) for a Saudi
    // national (leading digit '1'): prefix 123456789, check digit computed
    // as 7 so the weighted sum is a multiple of 10.
    [Fact]
    public void SaudiNationalId_AConstructedValidCitizenExample_MatchesShapeAndChecksum()
    {
        const string id = "1234567897";

        ValidatorPresets.SaudiNationalIdPattern.IsMatch(id).Should().BeTrue();
        ValidatorPresets.IsValidSaudiNationalIdChecksum(id).Should().BeTrue();
    }

    // Same derivation, leading digit '2' (Iqama / resident), proving both
    // legal lead digits are accepted by this one preset.
    [Fact]
    public void SaudiNationalId_AConstructedValidResidentExample_MatchesShapeAndChecksum()
    {
        const string id = "2345678904";

        ValidatorPresets.SaudiNationalIdPattern.IsMatch(id).Should().BeTrue();
        ValidatorPresets.IsValidSaudiNationalIdChecksum(id).Should().BeTrue();
    }

    // THE case a pattern-only implementation would wrongly accept: same
    // 10-digit shape as the citizen example above, check digit 7 -> 0, so
    // SaudiNationalIdPattern alone matches it -- only the checksum catches
    // the wrong check digit.
    [Fact]
    public void SaudiNationalId_AShapeValidExampleWithWrongCheckDigit_FailsOnlyTheChecksum()
    {
        const string id = "1234567890";

        ValidatorPresets.SaudiNationalIdPattern.IsMatch(id).Should().BeTrue();
        ValidatorPresets.IsValidSaudiNationalIdChecksum(id).Should().BeFalse();
    }

    [Theory]
    [InlineData("0234567897")] // leading digit '0' -- neither '1' nor '2'
    [InlineData("123456789")] // 9 digits, one short of the fixed 10
    [InlineData("12345678977")] // 11 digits, one too many
    public void SaudiNationalIdPattern_RejectsShapeInvalidExamples(string value) =>
        ValidatorPresets.SaudiNationalIdPattern.IsMatch(value).Should().BeFalse();

    // ──────────────────────────────────────────────
    //  Wave 2 Step 2.5 Task 5 -- EmiratiNationalId (784-YYYY-XXXXXXX-C,
    //  structure only). No published checksum exists -- see the preset's
    //  own doc comment for the sourcing behind that conclusion.
    // ──────────────────────────────────────────────

    [Fact]
    public void EmiratiNationalIdPattern_HasTheTimeoutWiredAtConstruction()
    {
        ValidatorPresets
            .EmiratiNationalIdPattern.MatchTimeout.Should()
            .Be(ValidatorPresets.MatchTimeout);
        ValidatorPresets
            .EmiratiNationalIdPattern.MatchTimeout.Should()
            .NotBe(Regex.InfiniteMatchTimeout);
    }

    [Fact]
    public void EmiratiNationalIdPattern_DoesNotUseNonBacktracking() =>
        ValidatorPresets
            .EmiratiNationalIdPattern.Options.HasFlag(RegexOptions.NonBacktracking)
            .Should()
            .BeFalse();

    [Fact]
    public void EmiratiNationalIdMaxLength_MatchesTheHyphenatedDisplayLength() =>
        ValidatorPresets.EmiratiNationalIdMaxLength.Should().Be(18);

    [Theory]
    [InlineData("784-1990-1234567-8")] // the canonical hyphenated display format (18 chars)
    [InlineData("784199012345678")] // the same number, unpunctuated (15 chars) -- also accepted
    public void EmiratiNationalIdPattern_AcceptsStructurallyValidExamples(string value) =>
        ValidatorPresets.EmiratiNationalIdPattern.IsMatch(value).Should().BeTrue();

    [Theory]
    [InlineData("783-1990-1234567-8")] // wrong country-code prefix -- not 784
    [InlineData("784-199-1234567-8")] // year group only 3 digits
    [InlineData("784-1990-123456-8")] // sequence group only 6 digits
    public void EmiratiNationalIdPattern_RejectsStructurallyInvalidExamples(string value) =>
        ValidatorPresets.EmiratiNationalIdPattern.IsMatch(value).Should().BeFalse();

    // ──────────────────────────────────────────────
    //  Wave 2 Step 2.5 Task 6 -- NumericRange and LengthRange parsing (fact
    //  sheet §3: neither needs a regex; these are pure string/number-parsing
    //  functions, tested directly rather than through TextValueTypeHandler.
    //  R7 is the throughline: every malformed-shape case below must return
    //  false, NEVER throw.
    // ──────────────────────────────────────────────

    [Theory]
    [InlineData("1,10")] // both bounds present
    [InlineData(",10")] // open-ended below
    [InlineData("1,")] // open-ended above
    [InlineData("-5.5,5.5")] // negative lower bound, decimals -- a legitimate range
    [InlineData(" 1 , 10 ")] // incidental whitespace around each half, trimmed away
    public void TryParseNumericRange_AcceptsWellFormedParams(string param) =>
        ValidatorPresets.TryParseNumericRange(param, out _, out _).Should().BeTrue();

    [Fact]
    public void TryParseNumericRange_ReadsBothBoundsCorrectly()
    {
        var ok = ValidatorPresets.TryParseNumericRange("1,10", out var min, out var max);

        ok.Should().BeTrue();
        min.Should().Be(1m);
        max.Should().Be(10m);
    }

    [Fact]
    public void TryParseNumericRange_OpenEndedSide_ParsesAsNull()
    {
        var ok = ValidatorPresets.TryParseNumericRange(",10", out var min, out var max);

        ok.Should().BeTrue();
        min.Should().BeNull();
        max.Should().Be(10m);
    }

    // R7 -- THE brief's own example: a malformed STORED param, e.g. from a
    // direct DB edit or an older admin build. Must return false, never throw.
    [Theory]
    [InlineData("abc,def")] // non-numeric on both sides -- the brief's own example
    [InlineData("abc,10")] // non-numeric lower bound only
    [InlineData("1,def")] // non-numeric upper bound only
    [InlineData("5")] // no comma at all -- not the "{min},{max}" shape
    [InlineData("1,2,3")] // too many commas
    [InlineData("10,1")] // min greater than max -- a logically incoherent range
    [InlineData("")] // blank -- ValidatorKindOwnership's gate normally prevents this at definition time, but a direct DB edit can still leave it
    [InlineData(null)] // null -- same reasoning as blank
    [InlineData("1,000,000")] // embedded thousands separators collide with the "{min},{max}" delimiter itself
    public void TryParseNumericRange_RejectsMalformedParams_WithoutThrowing(string? param)
    {
        var act = () => ValidatorPresets.TryParseNumericRange(param, out _, out _);

        act.Should().NotThrow();
        act().Should().BeFalse();
    }

    [Theory]
    [InlineData("5")]
    [InlineData("-3.25")]
    [InlineData("0")]
    public void TryParseNumericRangeValue_AcceptsWellFormedNumbers(string text) =>
        ValidatorPresets.TryParseNumericRangeValue(text, out _).Should().BeTrue();

    [Theory]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("1,234")] // thousands separator -- deliberately not allowed, see NumericRangeStyles' own doc comment
    public void TryParseNumericRangeValue_RejectsNonNumericText_WithoutThrowing(string text)
    {
        var act = () => ValidatorPresets.TryParseNumericRangeValue(text, out _);

        act.Should().NotThrow();
        act().Should().BeFalse();
    }

    [Theory]
    [InlineData("2,5")]
    [InlineData(",5")]
    [InlineData("2,")]
    [InlineData("0,0")] // both bounds zero -- degenerate but well-formed
    public void TryParseLengthRange_AcceptsWellFormedParams(string param) =>
        ValidatorPresets.TryParseLengthRange(param, out _, out _).Should().BeTrue();

    [Fact]
    public void TryParseLengthRange_ReadsBothBoundsCorrectly()
    {
        var ok = ValidatorPresets.TryParseLengthRange("2,5", out var min, out var max);

        ok.Should().BeTrue();
        min.Should().Be(2);
        max.Should().Be(5);
    }

    // R7, LengthRange's own malformed-shape cases -- same fail-closed contract
    // as NumericRange above, plus a length-specific one (a negative character
    // count is nonsensical, not merely an unusual open-ended bound).
    [Theory]
    [InlineData("abc,def")]
    [InlineData("5")]
    [InlineData("2,5,8")]
    [InlineData("5,2")] // min greater than max
    [InlineData("-1,5")] // negative lower bound -- nonsensical for a character count
    [InlineData("2,-5")] // negative upper bound
    [InlineData("2.5,5")] // a fractional character count is not a valid length bound
    [InlineData("")]
    [InlineData(null)]
    public void TryParseLengthRange_RejectsMalformedParams_WithoutThrowing(string? param)
    {
        var act = () => ValidatorPresets.TryParseLengthRange(param, out _, out _);

        act.Should().NotThrow();
        act().Should().BeFalse();
    }

    // ──────────────────────────────────────────────
    //  Wave 2 Step 2.5 Task 7 -- PostalCode + ruling R9's country set, EG, SA,
    //  US, GB, DE, FR, CA -- SEVEN countries, corrected post-implementation
    //  from an original eight that wrongly included AE. The UAE has no
    //  national postal-code system at all (confirmed against multiple
    //  independent address-format sources), so there was never a real format
    //  to validate against, loosely or otherwise -- unlike VehiclePlate
    //  (R11), which is permissive because plate formats genuinely vary by
    //  jurisdiction, an AE PostalCode pattern would validate NOTHING while an
    //  admin who enabled it believed they enabled something. AE is therefore
    //  absent from ValidatorPresets.SupportedPostalCodeCountries and gets its
    //  own dedicated, differently-worded rejection at the definition-time
    //  gate instead (see ValidatorKindOwnership's PostalCode block and
    //  CustomFieldValidatorOwnershipDriftTests.Rejects_TheUaeCountryCode_WithAnExplanatoryMessage).
    //  TryGetPostalCodePattern is the ONE case-normalizing lookup both
    //  ValidatorKindOwnership's definition-time gate and
    //  TextValueTypeHandler.RunPostalCode's value-time dispatch call --
    //  tested directly here, exactly as CustomFieldOptionsParser's shared
    //  logic is tested once rather than through every caller.
    // ──────────────────────────────────────────────

    [Fact]
    public void SupportedPostalCodeCountries_MatchesRulingR9sSevenCountries() =>
        ValidatorPresets
            .SupportedPostalCodeCountries.Should()
            .Equal("EG", "SA", "US", "GB", "DE", "FR", "CA");

    [Fact]
    public void SupportedPostalCodeCountriesDisplay_IsACommaJoinedList() =>
        ValidatorPresets
            .SupportedPostalCodeCountriesDisplay.Should()
            .Be("EG, SA, US, GB, DE, FR, CA");

    // AE was dropped from the country registry entirely (not merely
    // unsupported the way an arbitrary unrecognized code like "XX" is) --
    // pinned here at the ValidatorPresets level, distinct from
    // ValidatorKindOwnership's own dedicated AE rejection message, since this
    // is the lower-level fact ("no pattern exists for AE") that message is
    // built on top of.
    [Fact]
    public void TryGetPostalCodePattern_ReturnsFalse_ForAe_WithoutThrowing()
    {
        var act = () => ValidatorPresets.TryGetPostalCodePattern("AE", out _);

        act.Should().NotThrow();
        act().Should().BeFalse();
    }

    // TRAP 10 / TRAP 11, applied to all 7 country patterns at once rather than
    // one test per pattern (as SwiftBic/Iban/Imei above do individually) --
    // seven nearly-identical repeats of the same two assertions would add
    // volume without adding coverage; iterating the same public surface every
    // RunPostalCode call actually goes through (TryGetPostalCodePattern) means
    // a future 8th country added to the dictionary is automatically covered
    // too, the same "enumerate the real thing" discipline
    // ValidatorKindDispatchSymmetryTests.AllValidatorKinds uses.
    public static IEnumerable<object[]> AllSupportedPostalCodeCountries() =>
        ValidatorPresets.SupportedPostalCodeCountries.Select(country => new object[] { country });

    [Theory]
    [MemberData(nameof(AllSupportedPostalCodeCountries))]
    public void PostalCodePattern_HasTheTimeoutWiredAtConstruction_AndDoesNotUseNonBacktracking(
        string country
    )
    {
        ValidatorPresets.TryGetPostalCodePattern(country, out var pattern).Should().BeTrue();

        pattern!.MatchTimeout.Should().Be(ValidatorPresets.MatchTimeout);
        pattern.MatchTimeout.Should().NotBe(Regex.InfiniteMatchTimeout);
        pattern.Options.HasFlag(RegexOptions.NonBacktracking).Should().BeFalse();
    }

    [Fact]
    public void PostalCodeMaxLength_MatchesTheWidestSupportedNationalFormat() =>
        ValidatorPresets.PostalCodeMaxLength.Should().Be(16);

    // One real published valid example per supported country (R9's own
    // requirement, now 7 pairs after AE's removal).
    [Theory]
    [InlineData("EG", "11511")] // Cairo
    [InlineData("SA", "12345-6789")] // 5-digit base + National Address 4-digit extension
    [InlineData("US", "90210")] // Beverly Hills
    [InlineData("GB", "SW1A 1AA")] // Westminster
    [InlineData("DE", "10115")] // Berlin
    [InlineData("FR", "75001")] // Paris
    [InlineData("CA", "K1A 0B1")] // Ottawa
    public void TryGetPostalCodePattern_AcceptsAValidExamplePerCountry(
        string country,
        string postalCode
    )
    {
        ValidatorPresets.TryGetPostalCodePattern(country, out var pattern).Should().BeTrue();
        pattern!.IsMatch(postalCode).Should().BeTrue();
    }

    [Theory]
    [InlineData("EG", "1234")] // 4 digits, one short of the fixed 5
    [InlineData("SA", "123456789")] // 9 digits with no hyphen -- not the "NNNNN-NNNN" shape
    [InlineData("US", "123456")] // 6 digits, no hyphen -- neither valid ZIP shape
    [InlineData("GB", "12345")] // all-digit -- a UK postcode's outward code always starts with a letter
    [InlineData("DE", "1234")] // 4 digits, one short of the fixed 5
    [InlineData("FR", "ABCDE")] // letters where only digits are allowed
    [InlineData("CA", "D1A 1A1")] // 'D' is excluded from every position (OCR-confusable with '0')
    public void TryGetPostalCodePattern_RejectsAnInvalidExamplePerCountry(
        string country,
        string postalCode
    )
    {
        ValidatorPresets.TryGetPostalCodePattern(country, out var pattern).Should().BeTrue();
        pattern!.IsMatch(postalCode).Should().BeFalse();
    }

    // Canada Post's own published rule: W and Z are excluded from the FIRST
    // position only (reserved for future expansion) but are legal everywhere
    // else -- this is the one country whose excluded-letter rule is
    // position-dependent, so it gets its own dedicated pin beyond the single
    // valid/invalid pair above.
    [Fact]
    public void PostalCodeCanadaPattern_RejectsWAsTheFirstLetter_ButAcceptsItElsewhere()
    {
        ValidatorPresets.TryGetPostalCodePattern("CA", out var pattern).Should().BeTrue();

        pattern!.IsMatch("W1A 1A1").Should().BeFalse();
        pattern.IsMatch("K1W 1A1").Should().BeTrue();
    }

    // R9's own explicit requirement: "eg" and "EG" must take the identical
    // code path, never two different branches.
    [Fact]
    public void TryGetPostalCodePattern_NormalizesCase_LowercaseCountryCodeResolvesTheSamePattern()
    {
        var lowercaseFound = ValidatorPresets.TryGetPostalCodePattern(
            "eg",
            out var lowercasePattern
        );
        var uppercaseFound = ValidatorPresets.TryGetPostalCodePattern(
            "EG",
            out var uppercasePattern
        );

        lowercaseFound.Should().BeTrue();
        uppercaseFound.Should().BeTrue();
        lowercasePattern.Should().BeSameAs(uppercasePattern);
    }

    // R9's value-time fail-closed contract: an unsupported-but-well-formed
    // country, or any other malformed stored param, must never throw and must
    // never resolve a pattern. "AE" itself is pinned separately above
    // (TryGetPostalCodePattern_ReturnsFalse_ForAe_WithoutThrowing) since it
    // deserves its own name in a test failure message, not to be buried in
    // this generic theory.
    [Theory]
    [InlineData("XX")] // well-formed (2 ASCII letters) but not one of the 7 supported countries
    [InlineData("USA")] // 3 letters, not the 2-letter shape
    [InlineData("1A")] // not letters at all
    [InlineData("")]
    [InlineData(null)]
    public void TryGetPostalCodePattern_ReturnsFalse_ForAnUnsupportedOrMalformedCountry_WithoutThrowing(
        string? country
    )
    {
        var act = () => ValidatorPresets.TryGetPostalCodePattern(country, out _);

        act.Should().NotThrow();
        act().Should().BeFalse();
    }
}
