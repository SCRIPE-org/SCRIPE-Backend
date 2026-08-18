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
        ValidatorPresets.SwiftBicPattern.Options.HasFlag(RegexOptions.NonBacktracking).Should().BeFalse();

    [Fact]
    public void SwiftBicPattern_UsesTheHouseOptionSet() =>
        ValidatorPresets.SwiftBicPattern.Options.Should().Be(
            RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture);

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
        ValidatorPresets.IbanPattern.Options.HasFlag(RegexOptions.NonBacktracking).Should().BeFalse();

    [Fact]
    public void IbanPattern_UsesTheHouseOptionSet() =>
        ValidatorPresets.IbanPattern.Options.Should().Be(
            RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture);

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
        ValidatorPresets.ImeiPattern.Options.HasFlag(RegexOptions.NonBacktracking).Should().BeFalse();

    [Fact]
    public void ImeiPattern_UsesTheHouseOptionSet() =>
        ValidatorPresets.ImeiPattern.Options.Should().Be(
            RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture);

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
}
