using System.Text.RegularExpressions;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// The pattern table backing TextValueTypeHandler's <see cref="ValidatorKind"/>
/// dispatch (Wave 2 Step 2.5 Task 3). Every entry is a `static readonly Regex`
/// field declared on this ONE static class, deliberately: C# compiles all of a
/// type's field initializers into a single implicit static constructor, so
/// touching any one pattern (e.g. resolving <see cref="TextValueTypeHandler"/>
/// for a field that uses <see cref="ValidatorKind.SwiftBic"/>) forces the CLR to
/// run every field initializer in this class -- including ones a future task adds
/// for a kind no test happens to exercise that day. Without this, a malformed
/// pattern (bad syntax, or a lookaround combined with
/// <see cref="RegexOptions.NonBacktracking"/>, which this table never uses) would
/// throw <see cref="ArgumentException"/> at static-field init, surfacing as
/// <see cref="TypeInitializationException"/> on first resolution of
/// TextValueTypeHandler -- an opaque HTTP 500 on EVERY custom-field save,
/// including fields with no validator at all. Keeping every pattern on one type
/// turns that into an immediate test failure instead (see
/// TextValueTypeHandlerTests.Validate_TouchesEveryValidatorKind_WithoutThrowing).
///
/// Public (matching the ValueTypes folder's own SelectOptionsOwnership /
/// ValidatorKindOwnership precedent, not Helpers/CustomFieldOptionsParser's
/// internal one) so a unit test can assert the timeout is actually wired at
/// each pattern's construction (TRAP 11) without relying on reflection.
/// </summary>
public static class ValidatorPresets
{
    /// <summary>
    /// Per-call regex match timeout, wired into the <see cref="Regex"/>
    /// constructor's third argument (NOT a <see cref="CancellationToken"/> --
    /// that cannot interrupt a running <see cref="Regex.Match(string)"/>; a
    /// timeout only throws <see cref="RegexMatchTimeoutException"/> when supplied
    /// at construction). 100ms is a judgment call derived from THIS system's own
    /// constraints, not an external benchmark: TextValueTypeHandler.Validate runs
    /// the existing global 4000-char cap first (unchanged), then each preset caps
    /// its own input length again before its pattern ever runs (e.g. SwiftBic:
    /// 11 chars), so every string actually reaching a pattern here is short
    /// against an anchored, developer-owned regex -- real match time is
    /// microseconds and 100ms is three-plus orders of magnitude of headroom.
    /// Validate runs once per populated field inside one synchronous save loop
    /// (SaveEntityCustomFieldValuesCommandHandler), so even a many-field record's
    /// pathological worst case stays comfortably sub-second.
    /// </summary>
    public static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// ISO 9362 SWIFT/BIC: 4-letter institution code + 2-letter ISO 3166-1
    /// country code + 2-character location code, optionally followed by a
    /// 3-character branch code. Exactly 8 or 11 characters, no separators,
    /// upper-case only -- the submitted value is matched as-is; unlike
    /// OneOfList's deliberate case-sensitive comparison this isn't a lookup
    /// against a tenant-authored list, it's a fixed external spec, so a
    /// lower-case submission is simply not a valid code.
    ///
    /// RegexOptions.Compiled: house convention for a static readonly, long-lived
    /// pattern hit on every save (14 in-repo precedents, e.g.
    /// WebhookValidators.EventKeyPattern). CultureInvariant: this is an ASCII
    /// format check, not a culture-sensitive comparison. ExplicitCapture: no
    /// group here is ever retrieved by number.
    ///
    /// Deliberately NOT RegexOptions.NonBacktracking, here or anywhere in this
    /// class: it forbids lookarounds/backreferences that other patterns this
    /// table will host (IBAN, postal codes) legitimately need, and an
    /// incompatible pattern throws at type-init time (see this class's own doc
    /// comment) -- every preset in this table shares one consistent option set
    /// instead of each one making its own NonBacktracking judgment call.
    /// </summary>
    public static readonly Regex SwiftBicPattern = new(
        @"^[A-Z]{6}[A-Z0-9]{2}([A-Z0-9]{3})?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout);

    /// <summary>
    /// ISO 9362's own ceiling -- SWIFT/BIC is never longer than 11 characters.
    /// Enforced BEFORE <see cref="SwiftBicPattern"/> ever runs (ordering per fact
    /// sheet §4.2 step 2, independent of and in addition to
    /// TextValueTypeHandler's existing global 4000-char cap): a 4000-char input
    /// must never reach an 11-char anchored pattern, even one -- like this one --
    /// with no catastrophic-backtracking shape of its own. Establishing the cap
    /// here regardless keeps the discipline uniform for presets Tasks 4-7 add
    /// that may not be as inherently safe.
    /// </summary>
    public const int SwiftBicMaxLength = 11;
}
