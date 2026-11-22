using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Wave 3.2 Tier B Batch 1 (ruling R3). Phone is a plain <c>ValueText</c>
/// scalar, structured after <see cref="TextValueTypeHandler"/>'s precedent,
/// with no ValidatorKind dispatch (R1, same reasoning as
/// <see cref="EmailValueTypeHandler"/>'s own doc comment).
///
/// STORAGE (R3): canonical E.164 in <c>ValueText</c> ONLY. No separate
/// ISO-3166 region column, and no new NuGet dependency.
/// <c>ValueColumns.cs</c>'s own doc comment forecasts "Wave 3.2's Phone
/// region code" as a forward-looking design note -- R3 overrides that: it
/// was never a shipped commitment, and building it would mean an eighth
/// value column plus a three-provider migration in a wave that otherwise
/// touches zero DDL. The region is derivable from the E.164 number itself
/// for display purposes (the frontend already does exactly this --
/// <c>phone-input.tsx</c>'s <c>RPNInput.parsePhoneNumber(value)?.country</c>);
/// the known accepted gap is shared calling codes (NANP <c>+1</c> spans the
/// US, Canada and several Caribbean nations), which is a narrow display
/// imperfection, not a data-integrity fault.
///
/// VALIDATION (R3): structural E.164 GRAMMAR ONLY -- leading <c>+</c>, first
/// digit 1-9, 8 to 15 digits total -- implemented directly with a bounded
/// character loop, no regex (trap #6; CWE-1333) and no phone-parsing
/// library. The backend has no such library anywhere in the codebase
/// (verified by the pre-plan analysis's exhaustive grep across src/ and
/// every .csproj), and adding one is a supply-chain decision that deserves
/// its own review rather than being smuggled into a value-type wave.
///
/// THE DELIBERATE ASYMMETRY (R3, documented here at the one call site that
/// matters): this server validates SHAPE (is this string grammatically an
/// E.164 number at all?). SCRIPE-Frontend's <c>PhoneInput</c>
/// (<c>phone-input.tsx</c>) validates ASSIGNABILITY via libphonenumber --
/// i.e. whether the specific digits are actually assignable within the
/// selected country's real numbering plan. These are deliberately DIFFERENT
/// checks at different layers -- defence-in-depth, not duplicated logic: an
/// API caller who bypasses the UI could submit a shape-valid but never-
/// assigned number (e.g. "+10000000000" -- structurally 11 digits starting
/// with a non-zero digit, but not a real NANP number), and this handler
/// accepts it. That is an accepted DATA-QUALITY limitation, not a security
/// gap: nothing downstream trusts a stored Phone value to be a deliverable,
/// reachable number, only a syntactically well-formed one.
/// </summary>
public sealed class PhoneValueTypeHandler : IValueTypeHandler
{
    private readonly ILocalizer _l;

    public PhoneValueTypeHandler(ILocalizer localizer) => _l = localizer;

    public CustomFieldValueType Type => CustomFieldValueType.Phone;

    /// <summary>
    /// FieldConfigType "tel" mirrors SCRIPE-Frontend's generic-form.tsx
    /// FieldConfig["type"] union, which already carries a "tel" member (R6) --
    /// reusing a real frontend concept, not inventing one; it is also the
    /// natural home for wiring in the existing, mature <c>PhoneInput</c>
    /// component (R6). BadgeVariant "secondary" reused from Text/LongText/
    /// Email/Url -- same free-text-with-structural-constraint family; badge
    /// variants are not required to be unique.
    /// </summary>
    public ValueTypeDescriptor Descriptor =>
        new(
            LabelKey: "customField.valueTypes.phone",
            BadgeVariant: "secondary",
            HasPlaceholder: true,
            HasOptions: false,
            FieldConfigType: "tel"
        );

    public (object?, bool) Parse(object? raw) => ValueTypeParsing.ExtractScalar(raw);

    public bool IsEmpty(object? scalar) =>
        scalar is null || (scalar is string s && string.IsNullOrWhiteSpace(s));

    /// <summary>
    /// Trims surrounding whitespace, then checks E.164 grammar via
    /// <see cref="IsValidE164"/> -- no length cap beyond the grammar's own 15-
    /// digit ceiling is needed here (unlike Email/Url), since a value that
    /// passes <see cref="IsValidE164"/> is already at most 16 characters
    /// (one <c>+</c> plus up to 15 digits), far under the shared
    /// <c>ValueText</c> column's 4000-character limit.
    /// </summary>
    public Result<object?> Validate(object? scalar, CustomField definition)
    {
        var text = scalar?.ToString();
        var trimmed = text?.Trim() ?? string.Empty;

        if (!IsValidE164(trimmed))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.phoneInvalid", new { key = definition.Key }]
            );
        }

        return trimmed;
    }

    /// <summary>
    /// E.164 grammar, implemented directly as a bounded character scan --
    /// deliberately NOT a regex (R3, trap #6): a leading <c>+</c>, followed by
    /// 8 to 15 ASCII digits, the first of which must be 1-9 (E.164 numbers
    /// never start with a leading zero after the country-code position this
    /// handler does not otherwise parse out). No backtracking is possible in
    /// a single forward pass over a capped-length string, so there is no
    /// ReDoS surface to reason about in the first place -- unlike
    /// TextValueTypeHandler's timed-Regex ValidatorKind presets, this method
    /// never needs a timeout guard.
    /// </summary>
    private static bool IsValidE164(string candidate)
    {
        if (candidate.Length < 2 || candidate[0] != '+')
        {
            return false;
        }

        var digitCount = candidate.Length - 1;
        if (digitCount < MinE164Digits || digitCount > MaxE164Digits)
        {
            return false;
        }

        if (candidate[1] < '1' || candidate[1] > '9')
        {
            return false;
        }

        for (var i = 2; i < candidate.Length; i++)
        {
            if (candidate[i] < '0' || candidate[i] > '9')
            {
                return false;
            }
        }

        return true;
    }

    private const int MinE164Digits = 8;
    private const int MaxE164Digits = 15;

    public void Write(object? validatedScalar, ValueColumnWriter columns)
    {
        columns.SetValueText(validatedScalar as string);
        columns.SetValueNumber(null);
        columns.SetValueBoolean(null);
        columns.SetValueDate(null);
        columns.SetValueDateOnly(null);
        columns.SetValueTimeZoneId(null);
        columns.SetValueLongText(null);
    }

    public object? Project(ValueColumnReader columns) => columns.ValueText;
}
