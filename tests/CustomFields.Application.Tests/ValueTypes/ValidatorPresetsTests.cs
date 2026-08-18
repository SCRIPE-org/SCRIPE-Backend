using System.Text.RegularExpressions;
using CustomFields.Application.ValueTypes;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Wave 2 Step 2.5 Task 3. Pins the two guardrail properties
/// TextValueTypeHandler's harness depends on but that TextValueTypeHandlerTests
/// cannot itself exercise through Validate: SwiftBic's own per-kind 11-char cap
/// makes a genuine RegexMatchTimeoutException unreachable end-to-end (there is
/// no 11-character-or-shorter input that drives this anchored, bounded-quantifier
/// pattern anywhere near a 100ms match). Instead this file asserts the wiring
/// directly on the pattern object.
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
}
