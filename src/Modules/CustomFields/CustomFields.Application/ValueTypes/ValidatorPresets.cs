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

    /// <summary>
    /// Ruling R11: a DELIBERATELY PERMISSIVE pattern -- ASCII letters and
    /// digits plus space and hyphen, length 2-15, case-insensitive (both
    /// cases are included directly in the character class rather than via
    /// <see cref="RegexOptions.IgnoreCase"/>, keeping the RegexOptions set
    /// below identical to every other preset in this table).
    ///
    /// D2 explicitly declines to specify a jurisdiction-specific plate
    /// format, and there is no single format to specify: plate conventions
    /// vary by country and even within one country (letters vs.
    /// Arabic-numeral-only, separators, length). A wrong STRICT format is a
    /// tenant-blocking bug with NO workaround -- unlike over-permissiveness
    /// (which merely fails to catch a typo), over-strictness makes a
    /// tenant's real, legitimate plate permanently unsaveable on this
    /// field, with no escape hatch anywhere in this module.
    ///
    /// DO NOT "tighten" this into a jurisdiction-specific pattern without
    /// re-opening ruling R11 first -- doing so quietly converts a cosmetic
    /// validation gap into a hard outage for any tenant whose plate does
    /// not happen to match the newly-invented format.
    /// </summary>
    public static readonly Regex VehiclePlatePattern = new(
        @"^[A-Za-z0-9 \-]{2,15}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout);

    /// <summary>R11's own stated ceiling for the deliberately permissive shape above.</summary>
    public const int VehiclePlateMaxLength = 15;

    /// <summary>
    /// Egyptian National ID (الرقم القومي المصري), 14 digits, STRUCTURE
    /// ONLY -- no checksum. Published civil-registry structure (consistent
    /// across the Egyptian National Identity Card literature and multiple
    /// independent decoder implementations):
    ///   - digit 1: century indicator (2 = born 1900-1999, 3 = born 2000-2099)
    ///   - digits 2-7: date of birth, YYMMDD
    ///   - digits 8-9: governorate code
    ///   - digits 10-13: serial number (its own last digit's parity encodes
    ///     gender -- odd = male, even = female; not independently checked
    ///     here, see below)
    ///   - digit 14: a check digit
    ///
    /// Digit 14 IS documented to exist as a check digit, but the Egyptian
    /// government has not published the algorithm that computes it -- every
    /// source found is a reverse-engineered guess (including one claiming
    /// "Luhn's algorithm"), not a confirmed government specification, and
    /// different guesses disagree with each other. Per this task's explicit
    /// instruction not to invent a checksum, this preset validates
    /// STRUCTURE ONLY (century marker, calendar-plausible month/day, and
    /// total length) and does NOT attempt to verify digit 14. An honest
    /// structural-only validator is strictly better than a confidently
    /// wrong checksum that would reject real Egyptian IDs.
    ///
    /// The governorate/serial/check-digit tail (digits 8-14) is
    /// deliberately left as a plain 7-digit run rather than enumerating
    /// known governorate codes: the exact valid code set is not
    /// authoritatively available in this codebase (Core.Application's
    /// CountryCurrencyMap is documented signup-UX-only, not a
    /// civil-registry code table -- fact sheet §3/§4.3) and guessing at it
    /// risks the same tenant-blocking failure the check-digit decision
    /// above is trying to avoid.
    /// </summary>
    public static readonly Regex EgyptianNationalIdPattern = new(
        @"^[23]\d{2}(0[1-9]|1[0-2])(0[1-9]|[12]\d|3[01])\d{7}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout);

    /// <summary>The format's own fixed length -- always exactly 14 digits.</summary>
    public const int EgyptianNationalIdMaxLength = 14;

    /// <summary>
    /// Saudi national ID / Iqama (resident ID) number: exactly 10 digits,
    /// the first of which is '1' for a Saudi national or '2' for a
    /// resident (Iqama holder) -- both are in scope for this one preset,
    /// matching how Saudi government-facing forms treat the two as the
    /// same 10-digit field shape. Structure and checksum confirmed against
    /// multiple independent sources describing the same algorithm (an SAP
    /// support knowledge article titled "National ID validation for Saudi
    /// Arabia", Socure's national-ID validation documentation, and the
    /// widely-ported alhazmy13/Saudi-ID-Validator library -- 15+ language
    /// ports of the identical algorithm; its published JavaScript source
    /// was read directly to pin the exact digit-index parity below rather
    /// than trusting a paraphrase).
    /// </summary>
    public static readonly Regex SaudiNationalIdPattern = new(
        @"^[12]\d{9}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout);

    /// <summary>The format's own fixed length -- always exactly 10 digits.</summary>
    public const int SaudiNationalIdMaxLength = 10;

    /// <summary>
    /// The Saudi ID/Iqama check-digit algorithm -- a Luhn-family checksum,
    /// confirmed against <see cref="SaudiNationalIdPattern"/>'s cited
    /// sources: walking the 10 digits LEFT to RIGHT (0-indexed), digits at
    /// EVEN indices (0, 2, 4, 6, 8 -- the 1st, 3rd, 5th, 7th and 9th
    /// digits) are doubled and, if the doubled value exceeds 9, its own two
    /// digits are summed (equivalent to subtracting 9); digits at ODD
    /// indices are added unmodified. The total must be a multiple of 10.
    ///
    /// This is mathematically the SAME Luhn algorithm as
    /// <see cref="IsValidImeiChecksum"/> above -- doubling every second
    /// digit counting from the digit immediately left of the rightmost
    /// (check) digit -- just walked from the opposite end over 10 digits
    /// instead of 15 (for an even-length number the two walks land on the
    /// same set of positions); it is not a different or invented algorithm.
    ///
    /// Requires the input to already match <see cref="SaudiNationalIdPattern"/>
    /// (10 ASCII digits), mirroring every other checksum in this file.
    /// </summary>
    public static bool IsValidSaudiNationalIdChecksum(string id)
    {
        var sum = 0;
        for (var i = 0; i < id.Length; i++)
        {
            var digit = id[i] - '0';
            if (i % 2 == 0)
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

    /// <summary>
    /// UAE Emirates ID: "784-YYYY-XXXXXXX-C" -- 784 is the UAE's fixed ISO
    /// 3166-1 numeric country-code prefix, YYYY a 4-digit year, XXXXXXX a
    /// 7-digit sequence, and a single trailing check digit C (15 digits
    /// total; 18 characters with the 3 conventional hyphens -- the shape
    /// printed on the card itself and the one a tenant is most likely to
    /// copy/paste). Hyphens are OPTIONAL here (each "-?" below), so the
    /// bare 15-digit run is also accepted -- both denote the same number,
    /// and rejecting the unpunctuated form would be exactly the kind of
    /// unnecessary strictness R11 warns against for VehiclePlate.
    ///
    /// STRUCTURE ONLY -- no checksum. The UAE federal authority has not
    /// published the check-digit algorithm; the most-cited independent
    /// attempt (a GitHub gist explicitly built to test the Luhn algorithm
    /// against real Emirates ID cards) states it was tested against too
    /// small a sample to trust, and that the check digit "might not be
    /// using the Luhn algorithm" or may use it over a truncated sequence --
    /// i.e. even that attempt does not claim confidence. Implementing a
    /// guessed checksum here would reject real Emirates IDs, the same
    /// tenant-blocking failure this task was told to avoid.
    /// </summary>
    public static readonly Regex EmiratiNationalIdPattern = new(
        @"^784-?\d{4}-?\d{7}-?\d$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout);

    /// <summary>The hyphenated display format's own length -- 15 digits + 3 separators.</summary>
    public const int EmiratiNationalIdMaxLength = 18;

    /// <summary>
    /// NumberStyles shared by NumericRange's bound-parsing and its submitted-value
    /// parsing (Wave 2 Step 2.5 Task 6). Deliberately excludes
    /// <see cref="NumberStyles.AllowThousands"/>: that style treats ',' as a group
    /// separator under <see cref="CultureInfo.InvariantCulture"/>, which would
    /// collide with the ',' this preset's own ValidatorParam uses to separate
    /// "{min},{max}" -- every value parsed with this style (both the two bound
    /// halves and the submitted text) is read the same restrictive way on purpose,
    /// so "1,234" is never ambiguous between "one thousand two hundred
    /// thirty-four" and "not a number".
    /// </summary>
    private const NumberStyles NumericRangeStyles = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;

    /// <summary>
    /// Parses a <see cref="ValidatorKind.NumericRange"/> ValidatorParam of the
    /// shape "{min},{max}", either side optionally blank for an open-ended bound
    /// (ruling table, fact sheet §0 C1 row 9). Returns false -- NEVER throws --
    /// for any param that does not match that shape: not exactly one comma, a
    /// non-blank side that isn't a valid decimal, or a min greater than max. This
    /// is the R7 fail-closed contract: a malformed STORED param (a direct DB edit,
    /// or a field created by an older admin build) must reject the value at
    /// validation time, not throw -- an uncaught exception here is an HTTP 500,
    /// because SaveEntityCustomFieldValuesCommandHandler's only catch filters
    /// DbUpdateException on UNIQUE/duplicate and lets anything else from this
    /// validation loop escape to the global handler.
    ///
    /// Deliberately does NOT hard-fail on a null param: (null ?? "").Split(',')
    /// yields a single empty element, so it falls out through the "not exactly 2
    /// parts" branch below like any other malformed shape, rather than needing
    /// its own null check.
    /// </summary>
    public static bool TryParseNumericRange(string? param, out decimal? min, out decimal? max)
    {
        min = null;
        max = null;

        var parts = (param ?? string.Empty).Split(',');
        if (parts.Length != 2)
        {
            return false;
        }

        if (!TryParseOptionalDecimal(parts[0], out min) || !TryParseOptionalDecimal(parts[1], out max))
        {
            min = null;
            max = null;
            return false;
        }

        if (min is not null && max is not null && min > max)
        {
            min = null;
            max = null;
            return false;
        }

        return true;
    }

    private static bool TryParseOptionalDecimal(string part, out decimal? value)
    {
        var trimmed = part.Trim();
        if (trimmed.Length == 0)
        {
            value = null;
            return true;
        }

        if (decimal.TryParse(trimmed, NumericRangeStyles, CultureInfo.InvariantCulture, out var parsed))
        {
            value = parsed;
            return true;
        }

        value = null;
        return false;
    }

    /// <summary>
    /// Parses a <see cref="ValidatorKind.NumericRange"/> submitted VALUE (not the
    /// param) using the same restrictive <see cref="NumericRangeStyles"/> as the
    /// bound halves above, for the same anti-ambiguity reason.
    /// </summary>
    public static bool TryParseNumericRangeValue(string text, out decimal value) =>
        decimal.TryParse(text, NumericRangeStyles, CultureInfo.InvariantCulture, out value);

    /// <summary>
    /// Parses a <see cref="ValidatorKind.LengthRange"/> ValidatorParam of the
    /// shape "{min},{max}" -- same two-part, optionally-blank-side shape as
    /// <see cref="TryParseNumericRange"/>, but each side is a non-negative
    /// CHARACTER COUNT (int), not a decimal. Same R7 fail-closed contract: never
    /// throws, returns false for any param that isn't exactly two comma-separated
    /// parts, has a non-blank side that isn't a non-negative integer (a negative
    /// length bound is nonsensical and treated as malformed, not merely
    /// "everything passes"), or has min greater than max.
    /// </summary>
    public static bool TryParseLengthRange(string? param, out int? min, out int? max)
    {
        min = null;
        max = null;

        var parts = (param ?? string.Empty).Split(',');
        if (parts.Length != 2)
        {
            return false;
        }

        if (!TryParseOptionalNonNegativeInt(parts[0], out min) || !TryParseOptionalNonNegativeInt(parts[1], out max))
        {
            min = null;
            max = null;
            return false;
        }

        if (min is not null && max is not null && min > max)
        {
            min = null;
            max = null;
            return false;
        }

        return true;
    }

    private static bool TryParseOptionalNonNegativeInt(string part, out int? value)
    {
        var trimmed = part.Trim();
        if (trimmed.Length == 0)
        {
            value = null;
            return true;
        }

        if (int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed >= 0)
        {
            value = parsed;
            return true;
        }

        value = null;
        return false;
    }

    // ──────────────────────────────────────────────
    //  Wave 2 Step 2.5 Task 7 -- PostalCode + ruling R9's country set.
    // ──────────────────────────────────────────────

    /// <summary>
    /// Ruling R9 (CORRECTED post-implementation -- see below): the closed
    /// set of countries PostalCode ships patterns for in v1 -- EG, SA (two
    /// of the three national-ID presets' primary markets) plus US, GB, DE,
    /// FR, CA (the highest-volume postal formats among the remaining
    /// candidates). SEVEN countries, not eight. THIS is the one
    /// self-contained, explicit country registry PostalCode uses.
    /// Deliberately NOT Core.Application.Helpers.CountryCurrencyMap (a
    /// ~40-entry alpha-2-to-Currency map documented at its own doc comment
    /// as signup-UX-only, whose Resolve() falls back to USD for unknown
    /// input -- repurposing it here would silently accept ~32 countries this
    /// preset has no pattern for) and NOT GeoIpApplicationHelper.IsValidCountry
    /// (a private 2-letter SHAPE check with no notion of which countries are
    /// actually supported). There is no ISO 3166 registry anywhere in this
    /// codebase (fact sheet §3 row 8) -- this list is it, for this one
    /// preset. Order is R9's own stated order; ValidatorKindOwnership's
    /// definition-time rejection message lists the supported countries in
    /// this order so an admin sees a stable, predictable list every time.
    ///
    /// AE CORRECTION: R9's original ruling named EG, SA, AE, US, GB, DE, FR,
    /// CA -- eight countries, AE included because the three national-ID
    /// presets establish EG/SA/AE as this product's primary markets. That
    /// was wrong for AE specifically: the UAE has no national postal-code
    /// system at all (confirmed against multiple independent address-format
    /// sources), so there was never a real format to validate, loosely or
    /// otherwise -- unlike VehiclePlate (R11), where a real thing is being
    /// validated permissively because jurisdictions genuinely vary, PostalCode
    /// for AE would have validated NOTHING while implying to an admin that it
    /// validated something. That false confidence is worse than the option
    /// not existing, so AE was dropped from this set post-implementation (its
    /// pattern, dictionary entry and tests removed) and now gets its own
    /// named rejection at the definition-time gate instead -- see
    /// ValidatorKindOwnership's PostalCode block for the explanatory message
    /// UAE admins actually see.
    /// </summary>
    public static readonly IReadOnlyList<string> SupportedPostalCodeCountries =
        ["EG", "SA", "US", "GB", "DE", "FR", "CA"];

    /// <summary>
    /// Comma-joined display form of <see cref="SupportedPostalCodeCountries"/>,
    /// interpolated into ValidatorKindOwnership's definition-time rejection
    /// message (R9: "reject unknown countries there with a clear error
    /// naming the supported list", so the admin can self-correct).
    /// </summary>
    public static readonly string SupportedPostalCodeCountriesDisplay =
        string.Join(", ", SupportedPostalCodeCountries);

    /// <summary>
    /// Egyptian postal code: exactly 5 digits, no separators. Published
    /// structure (Egypt Post / multiple independent address-format guides,
    /// cross-checked against the UPU's own Egypt addressing profile): the
    /// first three digits identify the governorate, the last two the postal
    /// district within it -- this preset validates the fixed 5-digit SHAPE
    /// only, the same "no invented sub-structure" discipline
    /// <see cref="EgyptianNationalIdPattern"/>'s own doc comment already
    /// applies to that preset's governorate/serial digits.
    /// </summary>
    public static readonly Regex PostalCodeEgyptPattern = new(
        @"^\d{5}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout);

    /// <summary>
    /// Saudi Arabian postal code: the 5-digit base code, optionally extended
    /// with a hyphen and the 4-digit National Address "additional number" (a
    /// business/PO-Box address commonly carries only the 5-digit form; a
    /// street/villa address commonly carries the full 9-digit
    /// "NNNNN-NNNN" form) -- both are legitimate, independently published
    /// representations of the same underlying code, so both are accepted,
    /// mirroring <see cref="EmiratiNationalIdPattern"/>'s own "accept both
    /// the punctuated display form and the bare digit run" reasoning above.
    /// </summary>
    public static readonly Regex PostalCodeSaudiArabiaPattern = new(
        @"^\d{5}(-\d{4})?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout);

    // AE is DELIBERATELY ABSENT from this table -- not an oversight. The UAE
    // has no national postal-code system at all (confirmed against multiple
    // independent address-format sources), so there is no format here,
    // loose or strict, to validate against. An earlier version of this
    // preset shipped a deliberately-permissive placeholder pattern for AE
    // (mirroring VehiclePlatePattern's R11 reasoning), but that reasoning
    // does not actually transfer: VehiclePlate validates a real thing
    // permissively because plate formats genuinely vary by jurisdiction; AE
    // PostalCode would validate NOTHING while an admin who enabled it
    // believes they enabled something -- false confidence, which is worse
    // than the validator not existing. See SupportedPostalCodeCountries's
    // own "AE CORRECTION" note and ValidatorKindOwnership's PostalCode gate,
    // which now rejects AE by name with an explanation an admin can act on
    // (leave the field unvalidated) rather than folding it into the generic
    // unsupported-country message.

    /// <summary>
    /// US ZIP code: the 5-digit base code, optionally extended with the
    /// hyphenated 4-digit "ZIP+4" add-on (USPS's own published format).
    /// Both forms are independently valid.
    /// </summary>
    public static readonly Regex PostalCodeUnitedStatesPattern = new(
        @"^\d{5}(-\d{4})?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout);

    /// <summary>
    /// UK postcode: adapted from the UK government's own published
    /// data-standards regex for postcode validation -- outward code 2-4
    /// characters in one of four shapes (collapsed into the four
    /// alternatives below: AN, ANN, ANA, AANA), a space, then the fixed
    /// 3-character inward code (one digit followed by two letters) -- plus
    /// the historic fixed special case "GIR 0AA" (the old National Girobank
    /// code; still a technically valid postcode). Both letter-cases accepted
    /// directly in the character classes (matching
    /// <see cref="VehiclePlatePattern"/>'s convention, not
    /// <see cref="SwiftBicPattern"/>'s exact-case one) -- unlike an
    /// ISO-fixed code like SWIFT/BIC, a UK postcode typed in lower case is
    /// still the same real postcode, not a differently spec'd value. The
    /// space between outward and inward code is optional, matching how
    /// postcodes are commonly typed without it.
    /// </summary>
    public static readonly Regex PostalCodeUnitedKingdomPattern = new(
        @"^([Gg][Ii][Rr] 0[Aa]{2}|([A-Za-z][0-9]{1,2}|[A-Za-z][A-Ha-hJ-Yj-y][0-9]{1,2}|[A-Za-z][0-9][A-Za-z]|[A-Za-z][A-Ha-hJ-Yj-y][0-9][A-Za-z]?) ?[0-9][A-Za-z]{2})$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout);

    /// <summary>
    /// German Postleitzahl: exactly 5 digits, no separators (Deutsche
    /// Post's own published format -- unlike France below, a leading zero is
    /// legitimate, e.g. Dresden-area codes begin with "01", so this is a
    /// plain digit-shape check with no leading-digit restriction).
    /// </summary>
    public static readonly Regex PostalCodeGermanyPattern = new(
        @"^\d{5}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout);

    /// <summary>
    /// French postal code: exactly 5 digits (La Poste's own published
    /// format; the first two digits are the département number, including
    /// the "97x"/"98x" overseas-territory prefixes -- still five digits
    /// overall, so no separate sub-structure is needed here).
    /// </summary>
    public static readonly Regex PostalCodeFrancePattern = new(
        @"^\d{5}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout);

    /// <summary>
    /// Canadian postal code: "A1A 1A1" -- letter, digit, letter, optional
    /// space, digit, letter, digit. Canada Post's own published rule
    /// excludes the letters D, F, I, O, Q and U from every position (avoids
    /// OCR confusion with 0/1 and other letters) and additionally excludes W
    /// and Z from the FIRST position only (reserved for future expansion) --
    /// the two letter character classes below are deliberately different for
    /// that reason: the first-position class omits D/F/I/O/Q/U/W/Z, the
    /// second/third-position class omits only D/F/I/O/Q/U. Both letter-cases
    /// accepted directly in the character classes, same convention as
    /// <see cref="PostalCodeUnitedKingdomPattern"/> above and for the same
    /// reason (a postal code typed in lower case is still the same real
    /// code).
    /// </summary>
    public static readonly Regex PostalCodeCanadaPattern = new(
        @"^[ABCEGHJKLMNPRSTVXYabceghjklmnprstvxy]\d[ABCEGHJKLMNPRSTVWXYZabceghjklmnprstvwxyz] ?\d[ABCEGHJKLMNPRSTVWXYZabceghjklmnprstvwxyz]\d$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        MatchTimeout);

    /// <summary>
    /// Fact sheet §4.2 / this task's own instruction: PostalCode's per-kind
    /// length ceiling is 16, the widest of the 7 supported national formats
    /// (Saudi Arabia's and the US's 9-digit "NNNNN-NNNN" forms top out at 10
    /// characters; the UK and Canada space-separated forms top out at 8 and
    /// 7 respectively) with deliberate headroom, the same discipline every
    /// other capped preset in this table follows. Unaffected by AE's removal
    /// (see the "AE CORRECTION" note above) -- AE was never the widest entry.
    /// </summary>
    public const int PostalCodeMaxLength = 16;

    /// <summary>
    /// The one country-to-pattern registry PostalCode's value-time dispatch
    /// reads. Declared AFTER every PostalCode*Pattern field above -- C#
    /// initializes a type's static fields in textual declaration order, and
    /// this dictionary literal reads each of those fields, so it must come
    /// after all of them in this file. Deliberately has no "AE" entry -- see
    /// the "AE is DELIBERATELY ABSENT" comment above
    /// <see cref="PostalCodeUnitedStatesPattern"/>.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, Regex> PostalCodePatternsByCountry =
        new Dictionary<string, Regex>
        {
            ["EG"] = PostalCodeEgyptPattern,
            ["SA"] = PostalCodeSaudiArabiaPattern,
            ["US"] = PostalCodeUnitedStatesPattern,
            ["GB"] = PostalCodeUnitedKingdomPattern,
            ["DE"] = PostalCodeGermanyPattern,
            ["FR"] = PostalCodeFrancePattern,
            ["CA"] = PostalCodeCanadaPattern,
        };

    /// <summary>
    /// The ONE case-normalizing lookup both ValidatorKindOwnership's
    /// definition-time membership check and
    /// TextValueTypeHandler.RunPostalCode's value-time dispatch call -- so
    /// "eg" and "EG" are never two different code paths anywhere in this
    /// preset (this task's own explicit requirement), and so the country
    /// registry above is never hand-copied a second time. Trims incidental
    /// whitespace and upper-invariant-cases before the lookup; tolerates a
    /// null <paramref name="countryParam"/> exactly like any other
    /// Dictionary.TryGetValue caller (never throws), which is what lets
    /// TextValueTypeHandler.RunPostalCode fail closed on a null/blank/
    /// unsupported STORED ValidatorParam (R7) without any extra guarding of
    /// its own.
    /// </summary>
    public static bool TryGetPostalCodePattern(string? countryParam, out Regex? pattern) =>
        PostalCodePatternsByCountry.TryGetValue(
            (countryParam ?? string.Empty).Trim().ToUpperInvariant(), out pattern);
}
