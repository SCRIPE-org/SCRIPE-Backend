using System.Text.RegularExpressions;
using Core.Application.Common;
using Core.Application.Localization;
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
    /// 7 pattern-driven presets Tasks 3-5 implement (SwiftBic 11, Iban 34,
    /// Imei 15, VehiclePlate 15, EgyptianNationalId 14, SaudiNationalId 10,
    /// EmiratiNationalId 18). Task 7 adds PostalCode (16); the 5 param-shape
    /// presets need no cap here at all -- they're bounded by ValidatorParam's
    /// own column length instead and bypass this timed-regex harness entirely.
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
        _ => null,
    };

    /// <summary>
    /// Exhaustive dispatch, now covering 7 of 13 kinds after Wave 2 Step 2.5
    /// Task 5 (VehiclePlate -- R11 deliberately permissive shape, no checksum;
    /// EgyptianNationalId -- structure only, no published checksum exists;
    /// SaudiNationalId -- structure + a Luhn-family checksum; EmiratiNationalId
    /// -- structure only, no published checksum exists), on top of Task 4's
    /// SwiftBic/Iban/Imei, plus a REJECTING default, both required by S-1.
    ///
    /// TRAP 2 / fact sheet §4.5: ServiceExtensions.cs registers
    /// JsonStringEnumConverter with no arguments, so AllowIntegerValues defaults
    /// to true -- an out-of-range integer like `999` deserializes cleanly onto a
    /// nullable ValidatorKind and reaches here untouched. The 6 other members
    /// that ARE legally definable today (ValidatorKindOwnership's Enum.IsDefined
    /// gate allows all 13) but have no case below yet -- PostalCode,
    /// NumericRange, LengthRange, OneOfList, WildcardContains, WildcardStartsWith,
    /// shipped incrementally by Tasks 6-7 -- fall through to the SAME default arm.
    /// A default that fell through to "no validator applied" would fail OPEN,
    /// directly violating S-1, for BOTH populations. This is intentionally
    /// conservative: a Text field whose ValidatorKind is legally attached but not
    /// yet wired into this switch rejects every value until its task ships,
    /// rather than silently accepting unvalidated data in the meantime.
    ///
    /// This switch and MaxLengthFor above are pinned in lockstep by
    /// ValidatorKindDispatchSymmetryTests (tests/.../ValueTypes) -- a kind
    /// dispatched here without a MaxLengthFor cap (or vice versa, for the 8
    /// pattern-driven kinds) fails that test regardless of whether either
    /// switch's own allowlist was updated.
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
