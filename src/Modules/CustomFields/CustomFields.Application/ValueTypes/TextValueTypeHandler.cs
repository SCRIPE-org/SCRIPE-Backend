using System.Globalization;
using System.Text.RegularExpressions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Helpers;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Ported verbatim from SaveEntityCustomFieldValuesCommandHandler.AssignScalar's
/// Text case and CustomFieldScalarExtractor's Text arm (Wave 2 Step 2.1). Gained
/// the ValidatorKind dispatch (Wave 2 Step 2.5 Task 3) and, with it, an
/// ILogger -- see Validate's own doc comment.
/// </summary>
public sealed class TextValueTypeHandler : IValueTypeHandler
{
    private readonly ILocalizer _l;
    private readonly ILogger<TextValueTypeHandler> _logger;

    public TextValueTypeHandler(ILocalizer localizer, ILogger<TextValueTypeHandler> logger)
    {
        _l = localizer;
        _logger = logger;
    }

    public CustomFieldValueType Type => CustomFieldValueType.Text;

    /// <summary>Mirrors VALUE_TYPE_CATALOG.Text (valueTypeRegistry.ts) exactly.</summary>
    public ValueTypeDescriptor Descriptor => new(
        LabelKey: "customField.valueTypes.text",
        BadgeVariant: "secondary",
        HasPlaceholder: true,
        HasOptions: false,
        FieldConfigType: "text");

    public (object?, bool) Parse(object? raw) => ValueTypeParsing.ExtractScalar(raw);

    public bool IsEmpty(object? scalar) =>
        scalar is null || (scalar is string s && string.IsNullOrWhiteSpace(s));

    /// <summary>
    /// The shipped column is 4000 on all three providers (character varying(4000) /
    /// nvarchar(4000) / VARCHAR2(4000)). Without this check an over-length value
    /// reaches the database and surfaces as an HTTP 500, because the calling
    /// handler's only catch filters on UNIQUE/duplicate.
    ///
    /// Provider caveat: this is a CHARACTER count. It is exact on PostgreSql
    /// (character semantics) and SqlServer (UTF-16 code units == string.Length).
    /// It is NOT exact on Oracle, where VARCHAR2(4000) defaults to BYTE semantics
    /// and no NLS_LENGTH_SEMANTICS=CHAR is set anywhere in this codebase -- so
    /// multi-byte text (Arabic is a first-class locale here) can still trip
    /// ORA-12899 below 4000 characters. Closing that needs a column-type change,
    /// i.e. a migration across all three providers, tracked separately.
    /// </summary>
    public Result<object?> Validate(object? scalar, CustomField definition)
    {
        var text = scalar?.ToString();

        if (text is not null && text.Length > MaxTextLength)
        {
            return Error.Validation(
                ErrorCodes.MaxLength,
                _l["customFields.values.textTooLong",
                    new { key = definition.Key, max = MaxTextLength }]);
        }

        // Wave 2 Step 2.5 Task 3 -- the ValidatorKind dispatch. Ordering is
        // load-bearing (fact sheet §4.2): this runs strictly AFTER the existing
        // global 4000-char cap above, never in its place -- dropping that check
        // would reintroduce the HTTP 500 it was added to prevent, since the only
        // catch in the calling handler (SaveEntityCustomFieldValuesCommandHandler)
        // filters DbUpdateException on UNIQUE/duplicate and lets anything else
        // escape to the global handler as a 500. Only runs when a validator is
        // actually attached and the value survived the length cap above -- Validate
        // is never called for a null/whitespace scalar in the first place
        // (SaveEntityCustomFieldValuesCommandHandler.cs gates the call behind
        // handler.IsEmpty; emptiness is IsRequired's job, not this method's).
        if (text is not null && definition.ValidatorKind is { } kind)
        {
            var perKindMax = MaxLengthFor(kind);
            if (perKindMax is { } max && text.Length > max)
            {
                return Error.Validation(
                    ErrorCodes.MaxLength,
                    _l["customFields.values.textTooLong",
                        new { key = definition.Key, max }]);
            }

            var validatorError = RunValidator(kind, text, definition);
            if (validatorError is not null)
            {
                return validatorError;
            }
        }

        return text;
    }

    private const int MaxTextLength = 4000;

    /// <summary>
    /// Per-kind length ceiling, checked BEFORE that kind's pattern ever runs
    /// (ordering step 2 of 4 in fact sheet §4.2) -- grounded in the format spec
    /// itself: a 4000-char input must never reach an 11-char (or 34-char, for
    /// Iban) anchored pattern. `null` means "no cap beyond the global 4000-char
    /// guard already enforced above" -- true today for every kind except the
    /// 8 pattern-driven presets Tasks 3-5 and 7 implement (SwiftBic 11, Iban
    /// 34, Imei 15, VehiclePlate 15, EgyptianNationalId 14, SaudiNationalId
    /// 10, EmiratiNationalId 18, PostalCode 16); the 5 param-shape presets
    /// need no cap here at all -- they're bounded by ValidatorParam's own
    /// column length instead and bypass this timed-regex harness entirely.
    /// This switch and RunValidator below are pinned in lockstep by
    /// ValidatorKindDispatchSymmetryTests -- see that class's own doc comment.
    /// </summary>
    private static int? MaxLengthFor(ValidatorKind kind) => kind switch
    {
        ValidatorKind.SwiftBic => ValidatorPresets.SwiftBicMaxLength,
        ValidatorKind.Iban => ValidatorPresets.IbanMaxLength,
        ValidatorKind.Imei => ValidatorPresets.ImeiMaxLength,
        ValidatorKind.VehiclePlate => ValidatorPresets.VehiclePlateMaxLength,
        ValidatorKind.EgyptianNationalId => ValidatorPresets.EgyptianNationalIdMaxLength,
        ValidatorKind.SaudiNationalId => ValidatorPresets.SaudiNationalIdMaxLength,
        ValidatorKind.EmiratiNationalId => ValidatorPresets.EmiratiNationalIdMaxLength,
        ValidatorKind.PostalCode => ValidatorPresets.PostalCodeMaxLength,
        _ => null,
    };

    /// <summary>
    /// Exhaustive dispatch, now covering all 13 kinds after Wave 2 Step 2.5
    /// Task 7 added PostalCode (ruling R9's country-keyed pattern lookup, see
    /// RunPostalCode's own doc comment) on top of Task 6's five param-shape
    /// presets below (NumericRange, LengthRange, OneOfList, WildcardContains,
    /// WildcardStartsWith -- fact sheet §3: NONE of these five needs a regex;
    /// they parse <see cref="CustomField.ValidatorParam"/> or compare it
    /// directly against the submitted text, and bypass the timed
    /// pattern/checksum harness above entirely, by design), Task 5's
    /// VehiclePlate/EgyptianNationalId/SaudiNationalId/EmiratiNationalId and
    /// Task 4's SwiftBic/Iban/Imei, plus a REJECTING default, required by
    /// S-1. No kind falls through to the default arm anymore; it stays as a
    /// permanent guard against a future 14th member reaching here unwired
    /// (and against TRAP 2's out-of-range integer case below).
    ///
    /// TRAP 2 / fact sheet §4.5: ServiceExtensions.cs registers
    /// JsonStringEnumConverter with no arguments, so AllowIntegerValues defaults
    /// to true -- an out-of-range integer like `999` deserializes cleanly onto a
    /// nullable ValidatorKind and reaches here untouched. A default that fell
    /// through to "no validator applied" would fail OPEN, directly violating
    /// S-1. This is intentionally conservative: a Text field whose ValidatorKind
    /// is legally attached but not yet wired into this switch rejects every
    /// value until its task ships, rather than silently accepting unvalidated
    /// data in the meantime.
    ///
    /// R7 (all five Task 6 arms): a malformed STORED ValidatorParam -- e.g.
    /// "abc,def" for NumericRange, or a null/blank param left behind by a
    /// direct DB edit or an older admin build that bypassed
    /// ValidatorKindOwnership's definition-time non-blank gate -- must FAIL
    /// CLOSED (reject the value) and must NEVER throw. Each of the five helper
    /// methods below documents its own specific guard against this.
    ///
    /// This switch and MaxLengthFor above are pinned in lockstep by
    /// ValidatorKindDispatchSymmetryTests (tests/.../ValueTypes) -- a kind
    /// dispatched here without a MaxLengthFor cap (or vice versa, for the 8
    /// pattern-driven kinds) fails that test regardless of whether either
    /// switch's own allowlist was updated. The five Task 6 kinds are the
    /// PERMANENT param-shape exemption from that cap (ParamShapeKinds in the
    /// test class), asserted there explicitly rather than silently excluded.
    /// </summary>
    private Error? RunValidator(ValidatorKind kind, string text, CustomField definition) => kind switch
    {
        ValidatorKind.SwiftBic => MatchPattern(
            ValidatorPresets.SwiftBicPattern, text, definition, kind, "customFields.values.swiftBicInvalid"),

        ValidatorKind.Iban => MatchPatternWithChecksum(
            ValidatorPresets.IbanPattern, ValidatorPresets.IsValidIbanChecksum, text, definition, kind,
            "customFields.values.ibanInvalid"),

        ValidatorKind.Imei => MatchPatternWithChecksum(
            ValidatorPresets.ImeiPattern, ValidatorPresets.IsValidImeiChecksum, text, definition, kind,
            "customFields.values.imeiInvalid"),

        // Wave 2 Step 2.5 Task 5. R11: deliberately permissive, no checksum --
        // see VehiclePlatePattern's own doc comment for why a stricter pattern
        // would be a tenant-blocking bug, not merely a cosmetic gap.
        ValidatorKind.VehiclePlate => MatchPattern(
            ValidatorPresets.VehiclePlatePattern, text, definition, kind, "customFields.values.vehiclePlateInvalid"),

        // Structure only -- no published check-digit algorithm exists for the
        // Egyptian National ID (see EgyptianNationalIdPattern's own doc comment).
        ValidatorKind.EgyptianNationalId => MatchPattern(
            ValidatorPresets.EgyptianNationalIdPattern, text, definition, kind,
            "customFields.values.egyptianNationalIdInvalid"),

        // Structure + a real, independently-confirmed Luhn-family checksum --
        // see SaudiNationalIdPattern/IsValidSaudiNationalIdChecksum's doc comments.
        ValidatorKind.SaudiNationalId => MatchPatternWithChecksum(
            ValidatorPresets.SaudiNationalIdPattern, ValidatorPresets.IsValidSaudiNationalIdChecksum, text,
            definition, kind, "customFields.values.saudiNationalIdInvalid"),

        // Structure only -- no published check-digit algorithm exists for the
        // UAE Emirates ID (see EmiratiNationalIdPattern's own doc comment).
        ValidatorKind.EmiratiNationalId => MatchPattern(
            ValidatorPresets.EmiratiNationalIdPattern, text, definition, kind,
            "customFields.values.emiratiNationalIdInvalid"),

        // Wave 2 Step 2.5 Task 7 / ruling R9. Country-specific pattern chosen
        // dynamically from ValidatorParam -- see RunPostalCode's own doc
        // comment for the fail-closed contract on an unsupported/malformed
        // stored country.
        ValidatorKind.PostalCode => RunPostalCode(text, definition),

        // Wave 2 Step 2.5 Task 6 -- the five param-shape presets. None of them
        // touches MatchPattern/MatchPatternWithChecksum or ValidatorPresets'
        // timed Regex fields; see each helper's own doc comment for its R7
        // fail-closed guard against a malformed stored ValidatorParam.
        ValidatorKind.NumericRange => RunNumericRange(text, definition),
        ValidatorKind.LengthRange => RunLengthRange(text, definition),
        ValidatorKind.OneOfList => RunOneOfList(text, definition),
        ValidatorKind.WildcardContains => RunWildcardContains(text, definition),
        ValidatorKind.WildcardStartsWith => RunWildcardStartsWith(text, definition),

        _ => Error.Validation(
            ErrorCodes.InvalidFormat,
            _l["customFields.unsupportedValidatorKind", new { validatorKind = kind }]),
    };

    /// <summary>
    /// Runs one compiled, timed pattern and fails closed (S-1) on either outcome:
    /// no match, or a timeout. Must return Error.Validation specifically, not
    /// Error.Problem or an uncaught exception -- ErrorResponse.cs maps only
    /// ErrorType.Validation to HTTP 422; every other error type, and any
    /// exception that escapes the validation loop uncaught, lands on 500 (the
    /// calling handler's only catch is scoped to SaveChangesAsync's
    /// DbUpdateException, not this method).
    ///
    /// TRAP 11: RegexMatchTimeoutException is thrown ONLY because MatchTimeout
    /// was passed to the Regex constructor when each pattern in ValidatorPresets
    /// was built -- a CancellationToken cannot interrupt a running Regex.Match.
    /// </summary>
    private Error? MatchPattern(
        Regex pattern, string text, CustomField definition, ValidatorKind kind, string failureMessageKey)
    {
        try
        {
            return pattern.IsMatch(text)
                ? null
                : Error.Validation(ErrorCodes.InvalidFormat, _l[failureMessageKey, new { key = definition.Key }]);
        }
        catch (RegexMatchTimeoutException ex)
        {
            return TimedOutError(ex, definition, kind);
        }
    }

    /// <summary>
    /// Wave 2 Step 2.5 Task 4: the same fail-closed shape as
    /// <see cref="MatchPattern"/>, extended with a SECOND gate -- a checksum
    /// function only reached once the shape pattern has already matched. This
    /// is what Iban and Imei both need and SwiftBic does not: a pattern alone
    /// accepts a well-formed-looking value with a wrong check digit, which is
    /// exactly the case each preset's own tests pin (a real published valid
    /// example, a shape-valid example with a wrong check digit, and a
    /// shape-invalid example -- three distinct failure shapes because a
    /// pattern-only implementation would wrongly accept the second one).
    ///
    /// Ordering is load-bearing: the checksum functions in ValidatorPresets
    /// assume their input already matches the paired shape pattern (IBAN's
    /// indexes the first 4 characters unconditionally; IMEI's assumes exactly
    /// 15 ASCII digits) -- calling either checksum before the shape pattern
    /// has confirmed that shape would be a caller bug, not merely redundant.
    /// The shape pattern is still the ONLY part that can time out (fact sheet
    /// TRAP 11) -- the checksum functions are plain bounded loops over an
    /// already-length-capped string, no backtracking of any kind possible.
    ///
    /// Both outcomes (shape mismatch, or shape match with a failing checksum)
    /// deliberately return the SAME failureMessageKey -- from outside, "not
    /// shaped like an IBAN" and "shaped like an IBAN with the wrong check
    /// digit" are the same class of error for the tenant to fix, and fail-
    /// closed already means a timeout and a malformed value are
    /// indistinguishable to the client (TRAP 14); splitting this one further
    /// would add a distinction with no actionable difference.
    /// </summary>
    private Error? MatchPatternWithChecksum(
        Regex shapePattern, Func<string, bool> checksum, string text, CustomField definition,
        ValidatorKind kind, string failureMessageKey)
    {
        bool shapeMatches;
        try
        {
            shapeMatches = shapePattern.IsMatch(text);
        }
        catch (RegexMatchTimeoutException ex)
        {
            return TimedOutError(ex, definition, kind);
        }

        if (!shapeMatches || !checksum(text))
        {
            return Error.Validation(ErrorCodes.InvalidFormat, _l[failureMessageKey, new { key = definition.Key }]);
        }

        return null;
    }

    /// <summary>
    /// Wave 2 Step 2.5 Task 7 / ruling R9. Looks up the country-specific
    /// pattern keyed by <see cref="CustomField.ValidatorParam"/> via
    /// <see cref="ValidatorPresets.TryGetPostalCodePattern"/> -- the SAME
    /// case-normalizing lookup ValidatorKindOwnership's definition-time gate
    /// uses, so "eg" and "EG" are never a different code path here either --
    /// then runs the resolved pattern through the same timed
    /// <see cref="MatchPattern"/> harness every other pattern-driven preset
    /// in this switch uses.
    ///
    /// R9's SECOND, independent gate, restated for this preset specifically:
    /// even though ValidatorKindOwnership already rejects an unsupported
    /// country at definition time, a stored ValidatorParam can still reach
    /// here holding one anyway -- a direct DB edit, or a field created by an
    /// older admin build that predates this gate (R7's own scenario). If the
    /// lookup finds no pattern for the stored country, this FAILS CLOSED
    /// (rejects the value) rather than treating "unrecognized country" as
    /// "no validator attached" -- failing open here would violate S-1 the
    /// same way a fall-through RunValidator default would. Never throws:
    /// TryGetPostalCodePattern tolerates a null/blank/malformed param exactly
    /// like any other Dictionary.TryGetValue caller.
    /// </summary>
    private Error? RunPostalCode(string text, CustomField definition)
    {
        if (!ValidatorPresets.TryGetPostalCodePattern(definition.ValidatorParam, out var pattern))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.postalCodeInvalid", new { key = definition.Key }]);
        }

        return MatchPattern(pattern!, text, definition, ValidatorKind.PostalCode, "customFields.values.postalCodeInvalid");
    }

    /// <summary>
    /// Wave 2 Step 2.5 Task 6. Parses ValidatorParam as "{min},{max}" (either
    /// side optionally blank for an open-ended bound) via
    /// <see cref="ValidatorPresets.TryParseNumericRange"/> and checks the
    /// submitted text against it. No regex, no timeout -- this bypasses
    /// MatchPattern/MatchPatternWithChecksum and every timed Regex field in
    /// ValidatorPresets entirely (fact sheet §3: NumericRange needs no pattern
    /// at all).
    ///
    /// R7 fail-closed, three distinct ways, all reported identically (same
    /// reasoning as MatchPatternWithChecksum collapsing shape/checksum failures
    /// into one message -- from outside these are all "not a valid number in
    /// the allowed range" to the tenant): (1) TryParseNumericRange returns false
    /// for a malformed STORED param (e.g. "abc,def", or a null/blank param left
    /// by a direct DB edit bypassing ValidatorKindOwnership's definition-time
    /// gate) -- never throws; (2) the submitted text itself isn't a parseable
    /// number -- there is no number to range-check, so this rejects rather than
    /// silently passing; (3) a successfully parsed value that is simply outside
    /// the (successfully parsed) bounds. Written as three sequential guard
    /// clauses (never a chained `&&`/`||` across separately-cached booleans)
    /// so each `out var` stays provably assigned wherever it is read next.
    /// </summary>
    private Error? RunNumericRange(string text, CustomField definition)
    {
        if (!ValidatorPresets.TryParseNumericRange(definition.ValidatorParam, out var min, out var max))
        {
            return NumericRangeError(definition);
        }

        if (!ValidatorPresets.TryParseNumericRangeValue(text, out var value))
        {
            return NumericRangeError(definition);
        }

        if ((min is { } lo && value < lo) || (max is { } hi && value > hi))
        {
            return NumericRangeError(definition);
        }

        return null;
    }

    private Error NumericRangeError(CustomField definition) =>
        Error.Validation(ErrorCodes.Range, _l["customFields.values.numericRangeInvalid", new { key = definition.Key }]);

    /// <summary>
    /// Wave 2 Step 2.5 Task 6. Parses ValidatorParam as "{min},{max}" CHARACTER
    /// counts (either side optionally blank) via
    /// <see cref="ValidatorPresets.TryParseLengthRange"/> and checks the
    /// submitted text's Length against it. No regex, no timeout, same
    /// bypass-the-harness reasoning as <see cref="RunNumericRange"/>.
    ///
    /// Provider caveat (same one TextValueTypeHandler's own class doc comment
    /// already states for the global 4000-char cap): this is a CHARACTER count,
    /// not a database guard -- Oracle's VARCHAR2 is byte-semantic here (no
    /// NLS_LENGTH_SEMANTICS=CHAR anywhere in this codebase), so this check does
    /// not by itself prevent ORA-12899 on multi-byte text. That is an accepted,
    /// already-documented gap this preset inherits, not a new one.
    ///
    /// R7 fail-closed: a malformed STORED param (bad shape, a non-numeric or
    /// negative bound, or min greater than max -- see TryParseLengthRange) uses
    /// ErrorCodes.MaxLength with its OWN dedicated message
    /// (lengthRangeInvalid), never the tooShort/tooLong messages below, because
    /// those interpolate a {min}/{max} value this path does not have. The two
    /// legitimate breaches use the two error codes the task specifies: MaxLength
    /// when the value is too long, MinLength when it is too short.
    /// </summary>
    private Error? RunLengthRange(string text, CustomField definition)
    {
        if (!ValidatorPresets.TryParseLengthRange(definition.ValidatorParam, out var min, out var max))
        {
            return Error.Validation(
                ErrorCodes.MaxLength,
                _l["customFields.values.lengthRangeInvalid", new { key = definition.Key }]);
        }

        if (max is { } maxLen && text.Length > maxLen)
        {
            return Error.Validation(
                ErrorCodes.MaxLength,
                _l["customFields.values.lengthRangeTooLong", new { key = definition.Key, max = maxLen }]);
        }

        if (min is { } minLen && text.Length < minLen)
        {
            return Error.Validation(
                ErrorCodes.MinLength,
                _l["customFields.values.lengthRangeTooShort", new { key = definition.Key, min = minLen }]);
        }

        return null;
    }

    /// <summary>
    /// Wave 2 Step 2.5 Task 6 / ruling R8 -- the ONE genuine code reuse across
    /// all 13 presets (fact sheet §3). Delegates to
    /// <see cref="CustomFieldOptionsParser.ParseOptions"/>, the same
    /// newline-delimited parser SelectValueTypeHandler.Validate uses for
    /// definition.Options, rather than re-implementing the split. Comparison is
    /// StringComparer.Ordinal, matching SelectValueTypeHandler.cs's deliberate
    /// case-sensitivity (options/list entries are tenant-authored literal
    /// strings; two entries differing only by case are a legitimate distinct
    /// pair, so folding case here would make them collide) -- diverging from
    /// that convention would be a visible inconsistency between two
    /// near-identical features in one module. Unlike SelectValueTypeHandler,
    /// the submitted text is NOT trimmed before comparison here, matching every
    /// other kind in this switch (none of them trims `text`).
    ///
    /// R7 fail-closed, with no special-casing needed: ParseOptions never throws
    /// for any input, including null -- `(null ?? "").Split(...)` -- so a
    /// malformed/blank STORED ValidatorParam (a direct DB edit bypassing
    /// ValidatorKindOwnership's definition-time non-blank gate) parses to an
    /// EMPTY options array, and `Contains` on an empty array is simply always
    /// false. The fail-closed behaviour falls out of the existing parser's own
    /// contract; nothing extra to guard here.
    /// </summary>
    private Error? RunOneOfList(string text, CustomField definition)
    {
        var allowed = CustomFieldOptionsParser.ParseOptions(definition.ValidatorParam);
        if (!allowed.Contains(text, StringComparer.Ordinal))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.oneOfListInvalid", new { key = definition.Key }]);
        }

        return null;
    }

    /// <summary>
    /// Wave 2 Step 2.5 Task 6. Plain <see cref="string.Contains(string, StringComparison)"/>,
    /// StringComparison.Ordinal -- no regex, no timeout, bypasses the harness
    /// entirely (fact sheet §3).
    ///
    /// R7 fail-closed: ValidatorKindOwnership's definition-time gate guarantees
    /// a non-blank param when a field is FIRST saved through the normal admin
    /// path, but a direct DB edit or an older admin build can still leave
    /// ValidatorParam null on an existing row. `text.Contains(null)` throws
    /// ArgumentNullException -- an HTTP 500, since the calling handler's only
    /// catch filters DbUpdateException on UNIQUE/duplicate. Guarding explicitly
    /// with IsNullOrEmpty before calling Contains turns that into the same
    /// ordinary validation rejection as a genuine substring mismatch, never a
    /// throw.
    /// </summary>
    private Error? RunWildcardContains(string text, CustomField definition)
    {
        var param = definition.ValidatorParam;
        if (string.IsNullOrEmpty(param) || !text.Contains(param, StringComparison.Ordinal))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.wildcardContainsInvalid", new { key = definition.Key }]);
        }

        return null;
    }

    /// <summary>
    /// Wave 2 Step 2.5 Task 6. Plain <see cref="string.StartsWith(string, StringComparison)"/>,
    /// StringComparison.Ordinal -- same shape and same R7 null-param guard as
    /// <see cref="RunWildcardContains"/> (string.StartsWith(null) also throws
    /// ArgumentNullException), for the identical reason.
    /// </summary>
    private Error? RunWildcardStartsWith(string text, CustomField definition)
    {
        var param = definition.ValidatorParam;
        if (string.IsNullOrEmpty(param) || !text.StartsWith(param, StringComparison.Ordinal))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.wildcardStartsWithInvalid", new { key = definition.Key }]);
        }

        return null;
    }

    /// <summary>
    /// Shared by <see cref="MatchPattern"/> and
    /// <see cref="MatchPatternWithChecksum"/>: a timeout and a genuinely
    /// malformed value are both reported to the client identically (422,
    /// ErrorCodes.InvalidFormat) -- fail-closed means they must be
    /// indistinguishable from the outside, by design (TRAP 14 / R12). Logged
    /// at Warning so on-call has a server-side signal a client-facing 422
    /// alone can never give: a tenant with a permanently unsaveable field
    /// because a pattern is timing out on legitimate input, not because their
    /// input is actually malformed. Same "expected but noteworthy" convention
    /// as SaveEntityCustomFieldValuesCommandHandler's own D17 unique-
    /// constraint LogWarning.
    /// </summary>
    private Error TimedOutError(RegexMatchTimeoutException ex, CustomField definition, ValidatorKind kind)
    {
        _logger.LogWarning(
            ex,
            "Validator pattern match timed out for field {FieldKey} (validator kind {ValidatorKind})",
            definition.Key, kind);
        return Error.Validation(
            ErrorCodes.InvalidFormat,
            _l["customFields.values.validatorTimedOut", new { key = definition.Key }]);
    }

    public void Write(object? validatedScalar, Action<string?> setText, Action<decimal?> setNumber,
        Action<bool?> setBoolean, Action<DateTime?> setDate)
    {
        setText(validatedScalar as string);
        setNumber(null);
        setBoolean(null);
        setDate(null);
    }

    public object? Project(string? text, decimal? number, bool? boolean, DateTime? date) => text;
}
