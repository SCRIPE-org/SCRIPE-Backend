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
public sealed partial class TextValueTypeHandler : IValueTypeHandler
{
    private const int MaxTextLength = 4000;

    private readonly ILocalizer _l;
    private readonly ILogger<TextValueTypeHandler> _logger;

    public TextValueTypeHandler(ILocalizer localizer, ILogger<TextValueTypeHandler> logger)
    {
        _l = localizer;
        _logger = logger;
    }

    public CustomFieldValueType Type => CustomFieldValueType.Text;

    /// <summary>Mirrors VALUE_TYPE_CATALOG.Text (valueTypeRegistry.ts) exactly.</summary>
    public ValueTypeDescriptor Descriptor =>
        new(
            LabelKey: "customField.valueTypes.text",
            BadgeVariant: "secondary",
            HasPlaceholder: true,
            HasOptions: false,
            FieldConfigType: "text"
        );

    public (object?, bool) Parse(object? raw) => ValueTypeParsing.ExtractScalar(raw);

    public bool IsEmpty(object? scalar) =>
        scalar is null || (scalar is string s && string.IsNullOrWhiteSpace(s));

    /// <summary>
    /// The shipped column is 4000 on all three providers (character varying(4000) /
    /// nvarchar(4000) / VARCHAR2(4000)).
    /// </summary>
    public Result<object?> Validate(object? scalar, CustomField definition)
    {
        var text = scalar?.ToString();

        if (text is not null && text.Length > MaxTextLength)
        {
            return Error.Validation(
                ErrorCodes.MaxLength,
                _l[
                    "customFields.values.textTooLong",
                    new { key = definition.Key, max = MaxTextLength }
                ]
            );
        }

        if (text is not null && definition.ValidatorKind is { } kind)
        {
            var perKindMax = MaxLengthFor(kind);
            if (perKindMax is { } max && text.Length > max)
            {
                return Error.Validation(
                    ErrorCodes.MaxLength,
                    _l["customFields.values.textTooLong", new { key = definition.Key, max }]
                );
            }

            var validatorError = RunValidator(kind, text, definition);
            if (validatorError is not null)
            {
                return validatorError;
            }
        }

        return text;
    }

    private Error TimedOutError(
        RegexMatchTimeoutException ex,
        CustomField definition,
        ValidatorKind kind
    )
    {
        _logger.LogWarning(
            ex,
            "Validator pattern match timed out for field {FieldKey} (validator kind {ValidatorKind})",
            definition.Key,
            kind
        );
        return Error.Validation(
            ErrorCodes.InvalidFormat,
            _l["customFields.values.validatorTimedOut", new { key = definition.Key }]
        );
    }

    public void Write(object? validatedScalar, ValueColumnWriter columns)
    {
        columns.SetValueText(validatedScalar as string);
        columns.SetValueNumber(null);
        columns.SetValueBoolean(null);
        columns.SetValueDate(null);
    }

    public object? Project(ValueColumnReader columns) => columns.ValueText;
}
