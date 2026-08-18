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
    /// itself: a 4000-char input must never reach an 11-char anchored pattern.
    /// `null` means "no cap beyond the global 4000-char guard already enforced
    /// above" -- true today for every kind except SwiftBic, the only one this
    /// task implements. Tasks 4-7 add their own entries as they land (fact sheet
    /// §4.2: IBAN 34, IMEI 15, EG/SA/AE national IDs 14/10/18, PostalCode 16;
    /// VehiclePlate's cap is NOT ESTABLISHED yet, bundled with that preset's own
    /// task; the 5 param-shape presets need no cap here at all -- they're bounded
    /// by ValidatorParam's own column length instead and bypass this timed-regex
    /// harness entirely).
    /// </summary>
    private static int? MaxLengthFor(ValidatorKind kind) => kind switch
    {
        ValidatorKind.SwiftBic => ValidatorPresets.SwiftBicMaxLength,
        _ => null,
    };

    /// <summary>
    /// Exhaustive dispatch to the one preset this task proves end-to-end
    /// (SwiftBic -- ISO 9362, pure regex, no checksum, no jurisdiction judgment)
    /// plus a REJECTING default, both required by S-1.
    ///
    /// TRAP 2 / fact sheet §4.5: ServiceExtensions.cs registers
    /// JsonStringEnumConverter with no arguments, so AllowIntegerValues defaults
    /// to true -- an out-of-range integer like `999` deserializes cleanly onto a
    /// nullable ValidatorKind and reaches here untouched. The 12 other members
    /// that ARE legally definable today (ValidatorKindOwnership's Enum.IsDefined
    /// gate allows all 13) but have no case below yet -- Iban, EgyptianNationalId,
    /// SaudiNationalId, EmiratiNationalId, Imei, VehiclePlate, PostalCode,
    /// NumericRange, LengthRange, OneOfList, WildcardContains, WildcardStartsWith,
    /// shipped incrementally by Tasks 4-7 -- fall through to the SAME default arm.
    /// A default that fell through to "no validator applied" would fail OPEN,
    /// directly violating S-1, for BOTH populations. This is intentionally
    /// conservative: a Text field whose ValidatorKind is legally attached but not
    /// yet wired into this switch rejects every value until its task ships,
    /// rather than silently accepting unvalidated data in the meantime.
    /// </summary>
    private Error? RunValidator(ValidatorKind kind, string text, CustomField definition) => kind switch
    {
        ValidatorKind.SwiftBic => MatchPattern(
            ValidatorPresets.SwiftBicPattern, text, definition, kind, "customFields.values.swiftBicInvalid"),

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
            // TRAP 14 / R12: a timeout and a genuinely malformed value are both
            // reported to the client identically (422, ErrorCodes.InvalidFormat)
            // -- fail-closed means they must be indistinguishable from the
            // outside, by design. Logged at Warning so on-call has a
            // server-side signal a client-facing 422 alone can never give: a
            // tenant with a permanently unsaveable field because a pattern is
            // timing out on legitimate input, not because their input is
            // actually malformed. Same "expected but noteworthy" convention as
            // SaveEntityCustomFieldValuesCommandHandler's own D17 unique-
            // constraint LogWarning.
            _logger.LogWarning(
                ex,
                "Validator pattern match timed out for field {FieldKey} (validator kind {ValidatorKind})",
                definition.Key, kind);
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.validatorTimedOut", new { key = definition.Key }]);
        }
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
