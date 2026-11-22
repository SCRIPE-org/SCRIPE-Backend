using System.Net.Mail;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Wave 3.2 Tier B Batch 1 (ruling R1). Email is a plain <c>ValueText</c>
/// scalar, structured after <see cref="TextValueTypeHandler"/>'s precedent,
/// but deliberately does NOT carry a ValidatorKind dispatch: R1 -- Email/Url/
/// Phone are value TYPES, not <see cref="ValidatorKind"/> presets, and
/// <see cref="ValidatorKindOwnership"/>'s Text-only gate is not widened this
/// wave. A tenant that needs "email plus extra constraints" gets Text with a
/// validator kind instead; that is an accepted limitation (R1), not an
/// oversight.
///
/// Validated by structural PARSING, never regex (design doc §4.3; trap #6):
/// <see cref="MailAddress"/>'s own constructor is the parser, the same
/// mechanism this codebase already uses for email validation elsewhere
/// (<c>SendManualEmailCommandValidator.IsValidEmail</c>,
/// Core.Application/Features/Email/Commands) -- reused here as the
/// established in-repo precedent rather than inventing a second approach.
/// </summary>
public sealed class EmailValueTypeHandler : IValueTypeHandler
{
    private readonly ILocalizer _l;

    public EmailValueTypeHandler(ILocalizer localizer) => _l = localizer;

    public CustomFieldValueType Type => CustomFieldValueType.Email;

    /// <summary>
    /// FieldConfigType "email" mirrors SCRIPE-Frontend's own
    /// generic-form.tsx FieldConfig["type"] union, which already carries an
    /// "email" member (Wave 3.2 pre-plan analysis R6) -- reusing a real
    /// frontend concept, not inventing one, same precedent Wave 3.1's
    /// LongText/DateTime/MultiSelect set for "textarea"/"datetime"/
    /// "multi-select". BadgeVariant "secondary" reused from Text/LongText:
    /// Email is the same free-text-with-structural-constraint family:
    /// badge variants are not required to be unique (DateTime reused Date's
    /// "warning", MultiSelect reused Select's "default").
    /// </summary>
    public ValueTypeDescriptor Descriptor =>
        new(
            LabelKey: "customField.valueTypes.email",
            BadgeVariant: "secondary",
            HasPlaceholder: true,
            HasOptions: false,
            FieldConfigType: "email"
        );

    public (object?, bool) Parse(object? raw) => ValueTypeParsing.ExtractScalar(raw);

    public bool IsEmpty(object? scalar) =>
        scalar is null || (scalar is string s && string.IsNullOrWhiteSpace(s));

    /// <summary>
    /// Two checks, in this order:
    ///
    /// 1. The same shared-column defence every free-text ValueText handler in
    /// this module carries (TextValueTypeHandler's 4000-char guard,
    /// LongTextValueTypeHandler's 10,000-char guard): without it, an
    /// unbounded string that happens to parse as a syntactically valid
    /// address (a quoted local-part can be far longer than any real mailbox
    /// address ever is) would reach the database and trip the shared
    /// <c>ValueText</c> column's <c>HasMaxLength(4000)</c> constraint as an
    /// unhandled <c>DbUpdateException</c> -- an HTTP 500, since
    /// SaveEntityCustomFieldValuesCommandHandler's only catch filters on
    /// UNIQUE/duplicate. Checked BEFORE parsing, same ordering Text uses.
    ///
    /// 2. Structural parsing via <see cref="MailAddress"/> -- NOT regex (design
    /// doc §4.3 is explicit that regex is the wrong method here; trap #6).
    /// <c>addr.Address == trimmed</c> additionally rejects a display-name
    /// wrapper such as <c>"Name &lt;foo@bar.com&gt;"</c>: <see cref="MailAddress"/>
    /// parses that successfully but <c>.Address</c> would then differ from
    /// what was submitted, and a plain Email custom field has no concept of a
    /// display name to preserve.
    ///
    /// The address is stored EXACTLY as submitted after trimming surrounding
    /// whitespace -- no lowercasing, no other normalisation. Email local
    /// parts are case-sensitive per RFC 5321 (even though virtually no real
    /// mailbox provider treats them that way), so silently folding case here
    /// would risk rewriting tenant-entered data into something they didn't
    /// type, for no validation benefit.
    /// </summary>
    public Result<object?> Validate(object? scalar, CustomField definition)
    {
        var text = scalar?.ToString();
        var trimmed = text?.Trim() ?? string.Empty;

        if (trimmed.Length > MaxEmailLength)
        {
            return Error.Validation(
                ErrorCodes.MaxLength,
                _l[
                    "customFields.values.emailTooLong",
                    new { key = definition.Key, max = MaxEmailLength }
                ]
            );
        }

        if (!IsValidEmail(trimmed))
        {
            return Error.Validation(
                ErrorCodes.InvalidEmail,
                _l["customFields.values.emailInvalid", new { key = definition.Key }]
            );
        }

        return trimmed;
    }

    private const int MaxEmailLength = 4000;

    private static bool IsValidEmail(string candidate)
    {
        try
        {
            var parsed = new MailAddress(candidate);
            return parsed.Address == candidate;
        }
        catch (FormatException)
        {
            return false;
        }
    }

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
