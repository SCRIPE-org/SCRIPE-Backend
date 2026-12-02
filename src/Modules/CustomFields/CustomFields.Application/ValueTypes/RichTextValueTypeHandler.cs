using Core.Application.Common;
using Core.Application.Features.Html;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Handles rich-text formatted content authored in the product's rich-text editor.
/// Stores sanitized HTML markup in the <c>ValueLongText</c> column.
///
/// The wire payload is accepted as a JSON object with an "html" property.
/// Input is capped at 50,000 characters before parsing and sanitization to prevent denial-of-service,
/// and sanitized using an allowlist to strip dangerous elements (such as script tags or inline tracking).
/// </summary>
public sealed partial class RichTextValueTypeHandler : IValueTypeHandler
{
    private readonly ILocalizer _l;

    public RichTextValueTypeHandler(ILocalizer localizer) => _l = localizer;

    public CustomFieldValueType Type => CustomFieldValueType.RichText;

    /// <summary>
    /// Configures descriptor metadata for frontend form rendering.
    /// Maps to the "rich-text" frontend component with placeholder support.
    /// </summary>
    public ValueTypeDescriptor Descriptor =>
        new(
            LabelKey: "customField.valueTypes.richText",
            BadgeVariant: "secondary",
            HasPlaceholder: true,
            HasOptions: false,
            FieldConfigType: "rich-text"
        );

    /// <summary>
    /// Enforces character limits and sanitizes the raw HTML markup.
    /// Validates that raw input does not exceed 50,000 characters before parsing
    /// through the allowlist sanitizer to protect system performance.
    /// </summary>
    public Result<object?> Validate(object? scalar, CustomField definition)
    {
        if (scalar is not RichTextInput input)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.richTextInvalidShape", new { key = definition.Key }]
            );
        }

        var html = input.Html;

        if (html is not null && html.Length > MaxRichTextLength)
        {
            return Error.Validation(
                ErrorCodes.MaxLength,
                _l[
                    "customFields.values.richTextTooLong",
                    new { key = definition.Key, max = MaxRichTextLength }
                ]
            );
        }

        return HtmlAllowlistSanitizer.SanitizeRichText(html);
    }

    private const int MaxRichTextLength = 50_000;

    /// <summary>
    /// Persists the validated sanitized HTML string to <c>ValueLongText</c>
    /// and ensures all other value columns are explicitly set to null.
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
        columns.SetValueCurrencyCode(null);
        columns.SetValueTargetEntityTypeKey(null);
        columns.SetValueTargetEntityId(null);
    }

    /// <summary>
    /// Projects the stored <c>ValueLongText</c> into a <see cref="RichTextProjection"/> envelope.
    /// Returns null if the column is null or empty.
    /// </summary>
    public object? Project(ValueColumnReader columns) =>
        string.IsNullOrEmpty(columns.ValueLongText)
            ? null
            : new RichTextProjection(columns.ValueLongText);
}
