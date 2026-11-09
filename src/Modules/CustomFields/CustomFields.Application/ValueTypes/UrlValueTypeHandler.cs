using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Wave 3.2 Tier B Batch 1 (ruling R4). Url is a plain <c>ValueText</c>
/// scalar, structured after <see cref="TextValueTypeHandler"/>'s precedent,
/// with no ValidatorKind dispatch (R1, same reasoning as
/// <see cref="EmailValueTypeHandler"/>'s own doc comment).
///
/// THIS IS THE WAVE'S ONE GENUINE SECURITY RULING (R4). Url is the first
/// value type whose read path is expected to emit a live <c>&lt;a href&gt;</c>
/// anchor (SCRIPE-Frontend's <c>formatCustomFieldValue.tsx</c> has never
/// rendered one before now) -- a stored <c>javascript:</c>, <c>data:</c>,
/// <c>vbscript:</c> or <c>file:</c> value later rendered as a live anchor is
/// STORED XSS, not a hypothetical. This handler is the ONLY place that stops
/// it: nothing downstream re-checks the scheme before rendering.
///
/// Validated structurally via <see cref="Uri.TryCreate(string?, UriKind, out Uri?)"/>
/// plus an EXPLICIT scheme allowlist of exactly <c>http</c> and <c>https</c> --
/// never a regex (design doc §4.3; trap #6). Deliberately does NOT reuse
/// <c>Core.Application/Features/Webhooks/WebhookUrlPolicy.cs</c> as-is: that
/// policy is HTTPS-only and blocks loopback/localhost, which is correct for a
/// webhook DELIVERY target (an outbound HTTP call this server itself makes)
/// and wrong for a general-purpose Url custom field, where a tenant storing a
/// plain <c>http://companysite.com</c> -- or even an internal
/// <c>http://localhost:3000</c> during setup -- is legitimate data, not a
/// delivery target this server calls out to. <see cref="WebhookUrlPolicy"/>
/// is cited here as the structural PRECEDENT for "centralise scheme+host
/// policy in one static allowlist-driven checker", not copied as
/// implementation.
/// </summary>
public sealed class UrlValueTypeHandler : IValueTypeHandler
{
    private readonly ILocalizer _l;

    public UrlValueTypeHandler(ILocalizer localizer) => _l = localizer;

    public CustomFieldValueType Type => CustomFieldValueType.Url;

    /// <summary>
    /// FieldConfigType "url" mirrors SCRIPE-Frontend's generic-form.tsx
    /// FieldConfig["type"] union, which already carries a "url" member (R6) --
    /// reusing a real frontend concept, not inventing one. BadgeVariant
    /// "secondary" reused from Text/LongText/Email -- same free-text-with-
    /// structural-constraint family; badge variants are not required to be
    /// unique.
    /// </summary>
    public ValueTypeDescriptor Descriptor =>
        new(
            LabelKey: "customField.valueTypes.url",
            BadgeVariant: "secondary",
            HasPlaceholder: true,
            HasOptions: false,
            FieldConfigType: "url"
        );

    public (object?, bool) Parse(object? raw) => ValueTypeParsing.ExtractScalar(raw);

    public bool IsEmpty(object? scalar) =>
        scalar is null || (scalar is string s && string.IsNullOrWhiteSpace(s));

    /// <summary>
    /// Three checks, in this order:
    ///
    /// 1. The same shared-column defence every free-text ValueText handler in
    /// this module carries (see EmailValueTypeHandler.Validate's identical
    /// note): an arbitrarily long but structurally valid absolute URI (e.g. a
    /// very long query string) would otherwise reach the database and trip
    /// the shared <c>ValueText</c> column's <c>HasMaxLength(4000)</c>
    /// constraint as an unhandled 500. Checked first, same ordering Text uses.
    ///
    /// 2. <see cref="Uri.TryCreate(string?, UriKind, out Uri?)"/> with
    /// <see cref="UriKind.Absolute"/> -- rejects anything that isn't a
    /// well-formed absolute URI (a bare host with no scheme, e.g.
    /// "example.com", is NOT accepted; a field asking for a URL should not
    /// silently guess a scheme). This is structural parsing, not a regex --
    /// there is nothing here that can time out or catastrophically backtrack.
    ///
    /// 3. THE security gate: <c>uri.Scheme</c> must be exactly <c>http</c> or
    /// <c>https</c> (<see cref="AllowedSchemes"/>). <see cref="Uri.Scheme"/>
    /// is always lowercased by <see cref="Uri"/> itself, so this is an
    /// ordinal comparison against the two lowercase constants, not a
    /// case-insensitive one -- "HTTPS://x" still normalises to "https" before
    /// reaching this check. Every dangerous scheme the ruling names
    /// (<c>javascript:</c>, <c>data:</c>, <c>vbscript:</c>, <c>file:</c>)
    /// parses successfully as a syntactically valid absolute URI (step 2
    /// passes) but is rejected HERE, by not being in the allowlist -- this is
    /// the one gate in this whole batch where a missing case is a
    /// vulnerability, not a bug (see UrlValueTypeHandlerTests' one-test-per-
    /// dangerous-scheme coverage).
    ///
    /// Deliberately does NOT block loopback/private hosts the way
    /// WebhookUrlPolicy does (see class doc comment) -- that is a delivery-
    /// time SSRF concern for an outbound call this server makes, not a
    /// concern for data a tenant merely stores and a browser later opens in a
    /// new tab via <c>rel="noopener noreferrer"</c> (R4's stated render side).
    /// </summary>
    public Result<object?> Validate(object? scalar, CustomField definition)
    {
        var text = scalar?.ToString();
        var trimmed = text?.Trim() ?? string.Empty;

        if (trimmed.Length > MaxUrlLength)
        {
            return Error.Validation(
                ErrorCodes.MaxLength,
                _l[
                    "customFields.values.urlTooLong",
                    new { key = definition.Key, max = MaxUrlLength }
                ]
            );
        }

        if (
            !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || !AllowedSchemes.Contains(uri.Scheme)
        )
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.urlInvalid", new { key = definition.Key }]
            );
        }

        return trimmed;
    }

    private const int MaxUrlLength = 4000;

    /// <summary>
    /// Ordinal set: <see cref="Uri.Scheme"/> is always returned lowercased by
    /// <see cref="Uri"/> itself, and <see cref="Uri.UriSchemeHttp"/>/
    /// <see cref="Uri.UriSchemeHttps"/> are themselves the lowercase literals
    /// "http"/"https", so no case-insensitive comparer is needed here.
    /// </summary>
    private static readonly IReadOnlySet<string> AllowedSchemes = new HashSet<string>(
        StringComparer.Ordinal
    )
    {
        Uri.UriSchemeHttp,
        Uri.UriSchemeHttps,
    };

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
