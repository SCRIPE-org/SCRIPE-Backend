using System.Globalization;
using System.Numerics;
using System.Text;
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

    /// <summary>
    /// ISO 13616 IBAN SHAPE ONLY: 2-letter ISO 3166-1 country code, 2 decimal
    /// check digits, then 11-30 alphanumeric BBAN characters (total 15-34
    /// characters). Deliberately does NOT hard-code each country's exact BBAN
    /// length -- that per-country table is not the part of the spec that
    /// catches a wrong check digit anyway; <see cref="IsValidIbanChecksum"/>
    /// below is. A pattern alone accepts a well-formed IBAN with a wrong check
    /// digit (see ValidatorPresetsTests for a real published example proving
    /// exactly that).
    ///
    /// Style reference only, never imported: SCRIPE-Frontend's
    /// src/core/common/validation.ts:140 has a shape-only IBAN pattern. It has
    /// no checksum, is dead code (zero importers of the `iban` re-export), and
    /// is on the wrong side of the security boundary (S-1: the server is the
    /// boundary) -- this pattern is independently written against the ISO
    /// 13616 shape, not copied from it.
    ///
    /// Same RegexOptions house set as <see cref="SwiftBicPattern"/> and the
    /// same reasoning for each flag; see that field's doc comment. No
    /// lookaround, no nested/overlapping quantifiers -- linear-time to match,
    /// same as SwiftBic. Deliberately longer than SwiftBic's pattern (this was
    /// Task 3's own suggested next place to re-check TRAP 11 -- fact sheet's
    /// "revisit once a checksum/lookaround-bearing preset makes an
    /// adversarial-but-under-cap input plausible"), but still bounded and
    /// anchored, so the conclusion is unchanged: a genuine
    /// RegexMatchTimeoutException stays unreachable through Validate for this
    /// pattern too, on any string within the 34-char cap above. No test
    /// asserts that conclusion, on purpose -- a timing assertion here could
    /// only ever pass (this pattern's own shape guarantees it), which is the
    /// "test that cannot fail" this task was explicitly told not to add.
    /// </summary>
    public static readonly Regex IbanPattern = new(
        @"^[A-Z]{2}[0-9]{2}[A-Z0-9]{11,30}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout);

    /// <summary>ISO 13616's own ceiling -- no live IBAN exceeds 34 characters.</summary>
    public const int IbanMaxLength = 34;

    /// <summary>
    /// ISO 13616's checksum algorithm (== ISO 7064 MOD97-10): move the first 4
    /// characters (2-letter country + 2 check digits) to the end, replace every
    /// letter with its one- or two-digit alphabetic value (A=10 ... Z=35),
    /// interpret the resulting digit string as one big base-10 integer, and
    /// require it mod 97 == 1. THIS is what actually catches a wrong check
    /// digit; <see cref="IbanPattern"/> alone cannot.
    ///
    /// Requires the input to already match <see cref="IbanPattern"/> (the
    /// caller shape-checks first, mirroring the harness's own MaxLength-then-
    /// pattern ordering) -- this method indexes the first 4 characters
    /// unconditionally and assumes every remaining character is 0-9 or
    /// upper-case A-Z.
    ///
    /// Uses System.Numerics.BigInteger (BCL, no new package reference --
    /// CustomFields.Application.csproj only references CustomFields.Domain,
    /// Core.Application and EF Core) rather than a hand-rolled chunked-modulo
    /// loop: it is a direct transcription of the spec's own wording, and the
    /// 34-character cap above keeps the resulting decimal string well under
    /// 70 digits -- trivial for BigInteger, no realistic performance concern.
    /// </summary>
    public static bool IsValidIbanChecksum(string iban)
    {
        var rearranged = iban[4..] + iban[..4];
        var numeric = new StringBuilder(rearranged.Length * 2);
        foreach (var c in rearranged)
        {
            if (c is >= '0' and <= '9')
            {
                numeric.Append(c);
            }
            else
            {
                numeric.Append((c - 'A' + 10).ToString(CultureInfo.InvariantCulture));
            }
        }

        return BigInteger.Parse(numeric.ToString(), CultureInfo.InvariantCulture) % 97 == 1;
    }

    /// <summary>
    /// IMEI (International Mobile Equipment Identity, 3GPP TS 23.003): exactly
    /// 15 decimal digits, no separators, no letters (unlike the "SVN" display
    /// variant some devices show, which is out of scope -- ValidatorKind.Imei
    /// validates the 15-digit form the spec's own check digit is defined
    /// against). No IMEI reference pattern exists anywhere in either repo
    /// (fact sheet §3: zero case-insensitive hits for "luhn").
    ///
    /// Same RegexOptions house set and same linear-time-match reasoning as
    /// <see cref="SwiftBicPattern"/> and <see cref="IbanPattern"/>.
    /// </summary>
    public static readonly Regex ImeiPattern = new(
        @"^[0-9]{15}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout);

    /// <summary>3GPP TS 23.003's fixed length -- IMEI is always exactly 15 digits.</summary>
    public const int ImeiMaxLength = 15;

    /// <summary>
    /// The Luhn checksum (ISO/IEC 7812-1) IMEI's 15th digit is defined
    /// against. Requires the input to already match <see cref="ImeiPattern"/>
    /// (15 digits, caller shape-checks first). Walks the digits from the
    /// rightmost (the check digit itself, at loop index 0, is never doubled),
    /// doubling every second digit and subtracting 9 from any doubled result
    /// over 9 (equivalent to summing its own two digits), and requires the
    /// total to be a multiple of 10.
    /// </summary>
    public static bool IsValidImeiChecksum(string imei)
    {
        var sum = 0;
        for (var i = 0; i < imei.Length; i++)
        {
            var digit = imei[imei.Length - 1 - i] - '0';
            if (i % 2 == 1)
            {
                digit *= 2;
                if (digit > 9)
                {
                    digit -= 9;
                }
            }

            sum += digit;
        }

        return sum % 10 == 0;
    }
}
