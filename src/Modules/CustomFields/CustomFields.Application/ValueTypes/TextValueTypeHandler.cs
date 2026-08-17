using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Ported verbatim from SaveEntityCustomFieldValuesCommandHandler.AssignScalar's
/// Text case and CustomFieldScalarExtractor's Text arm (Wave 2 Step 2.1).
/// </summary>
public sealed class TextValueTypeHandler : IValueTypeHandler
{
    private readonly ILocalizer _l;

    public TextValueTypeHandler(ILocalizer localizer) => _l = localizer;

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

        return text;
    }

    private const int MaxTextLength = 4000;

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
