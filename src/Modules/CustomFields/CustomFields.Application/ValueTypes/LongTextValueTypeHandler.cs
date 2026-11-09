using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Wave 3.1 Task 5 (ruling R8). LongText is a genuinely separate capability
/// from Text, not a taller textarea over the same 4000-character column: it
/// writes its own <c>ValueLongText</c> column (Wave 3.1 Task 3), which
/// carries no <c>HasMaxLength</c> at the database level and therefore
/// renders PostgreSql `text`, SqlServer `nvarchar(max)`, and Oracle `CLOB`.
///
/// Structured after <see cref="TextValueTypeHandler"/>'s own precedent (its
/// const-and-check shape for the length guard) but deliberately does NOT
/// reuse its ValidatorKind dispatch: R8.4 -- "LongText carries no
/// ValidatorKind" -- <see cref="CustomFields.Application.ValueTypes"/>'s
/// ValidatorKindOwnership.cs Text-only gate is not widened this wave, so
/// this handler has no ILogger dependency either (nothing here can time out
/// a regex; there is no regex).
/// </summary>
public sealed class LongTextValueTypeHandler : IValueTypeHandler
{
    private readonly ILocalizer _l;

    public LongTextValueTypeHandler(ILocalizer localizer) => _l = localizer;

    public CustomFieldValueType Type => CustomFieldValueType.LongText;

    /// <summary>Mirrors VALUE_TYPE_CATALOG.LongText (valueTypeRegistry.ts, Wave 3.1 frontend Task 10) exactly.</summary>
    public ValueTypeDescriptor Descriptor =>
        new(
            LabelKey: "customField.valueTypes.longText",
            BadgeVariant: "secondary",
            HasPlaceholder: true,
            HasOptions: false,
            FieldConfigType: "textarea"
        );

    public (object?, bool) Parse(object? raw) => ValueTypeParsing.ExtractScalar(raw);

    public bool IsEmpty(object? scalar) =>
        scalar is null || (scalar is string s && string.IsNullOrWhiteSpace(s));

    /// <summary>
    /// App-level cap of 10,000 characters (ruling R8.2), enforced here BEFORE
    /// persistence -- same reason TextValueTypeHandler's own 4000-char guard
    /// exists: without it an over-length value reaches the database and
    /// surfaces as an HTTP 500, because the calling handler's only catch
    /// filters on UNIQUE/duplicate, not on a provider-specific length error.
    ///
    /// Provider caveat -- and this is NOT the same caveat TextValueTypeHandler
    /// documents for its own 4000-char guard, so it is not copied from there:
    /// this IS a CHARACTER count, and unlike Text's VARCHAR2(4000) guard, it
    /// IS exact on all three providers, Oracle included. Oracle's
    /// NLS_LENGTH_SEMANTICS (BYTE vs CHAR) governs only CHAR/VARCHAR2 storage;
    /// it has no effect on CLOB, which Oracle always stores and measures in
    /// characters regardless of that setting -- DBMS_LOB.GETLENGTH and SQL
    /// LENGTH() both return a character count for a CLOB column. So there is
    /// no equivalent to Text's "ORA-12899 below 4000 characters for
    /// multi-byte text" gap here: a LongText value at exactly 10,000
    /// characters -- Arabic or otherwise -- fits the column on every
    /// provider this app-level cap allows through. (This is also why R8
    /// treats CLOB as the fix for Text's Arabic gap, not an extension of it:
    /// the gap is specific to VARCHAR2's byte semantics and does not
    /// transfer to a CLOB-backed type.)
    /// </summary>
    public Result<object?> Validate(object? scalar, CustomField definition)
    {
        var text = scalar?.ToString();

        if (text is not null && text.Length > MaxLongTextLength)
        {
            return Error.Validation(
                ErrorCodes.MaxLength,
                _l[
                    "customFields.values.longTextTooLong",
                    new { key = definition.Key, max = MaxLongTextLength }
                ]
            );
        }

        return text;
    }

    private const int MaxLongTextLength = 10_000;

    /// <summary>
    /// Writes ValueLongText and explicitly nulls every other column,
    /// including the two other Wave 3.1 additions (ValueDateOnly,
    /// ValueTimeZoneId) that the five pre-3.1 handlers never touch at all
    /// (Task 2's own note: "the three unused ones simply go unwritten by the
    /// five existing handlers"). LongText is the first handler to actually
    /// own one of those three columns, so from here on "the rest left as
    /// this handler chooses to leave them" (IValueTypeHandler.Write's own
    /// doc comment) is exercised for real: nulling all six keeps D25's
    /// "exactly one column populated per row" invariant explicit rather than
    /// incidental.
    /// </summary>
    public void Write(object? validatedScalar, ValueColumnWriter columns)
    {
        columns.SetValueText(null);
        columns.SetValueNumber(null);
        columns.SetValueBoolean(null);
        columns.SetValueDate(null);
        columns.SetValueDateOnly(null);
        columns.SetValueTimeZoneId(null);
        columns.SetValueLongText(validatedScalar as string);
    }

    public object? Project(ValueColumnReader columns) => columns.ValueLongText;
}
