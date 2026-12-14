using System.Text.Json;
using System.Text.RegularExpressions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Commands.Tenant;

namespace Identity.Application.Validation;

/// <summary>
/// Defense-in-depth sanitizer and structural validator for branding, login page,
/// slot configuration, custom feature flags, and layout whitelist JSON payloads.
/// Rejects CSS injection (<c>@import</c>, <c>expression()</c>, backslash escapes,
/// <c>url()</c>, <c>image-set()</c>, <c>cross-fade()</c>, <c>customCss</c>),
/// script/HTML markup injection, unsafe URLs, prototype-pollution keys, and deep nesting.
/// </summary>
public static partial class BrandingJsonSanitizer
{
    private const int MaxDepth = 6;
    private const int MaxContainerEntries = 200;
    private const int MaxKeyLength = 128;

    /// <summary>
    /// Validation outcome containing either normalized canonical JSON or a human-readable rejection reason.
    /// </summary>
    public readonly record struct SanitizationResult(
        bool IsValid,
        string? SanitizedJson,
        string? ErrorMessage
    );

    private static readonly HashSet<string> ProhibitedKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "customCss",
        "custom_css",
        "rawCss",
        "raw_css",
        "css",
        "stylesheet",
        "inlineStyle",
        "inline_style",
        "rawHtml",
        "raw_html",
        "html",
        "innerHtml",
        "outerHtml",
        "dangerouslySetInnerHTML",
        "script",
        "scripts",
        "customScript",
        "custom_script",
        "customJs",
        "custom_js",
        "__proto__",
        "constructor",
        "prototype",
    };

    private static readonly HashSet<string> UrlKeyNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "url",
        "href",
        "src",
        "logo",
        "logoUrl",
        "darkLogoUrl",
        "lightLogoUrl",
        "favicon",
        "faviconUrl",
        "backgroundImage",
        "backgroundImageUrl",
        "heroImage",
        "heroImageUrl",
        "bannerImage",
        "bannerUrl",
        "termsOfServiceUrl",
        "privacyPolicyUrl",
        "supportUrl",
        "redirectUrl",
    };

    private static readonly Regex SafeIdentifierRegex = MySafeIdentifierRegex();
    private static readonly Regex HexColorRegex = MyHexColorRegex();
    private static readonly Regex CssEscapeRegex = MyCssEscapeRegex();
    private static readonly Regex CssCommentRegex = MyCssCommentRegex();
    private static readonly Regex DangerousCssDirectiveRegex = MyDangerousCssDirectiveRegex();
    private static readonly Regex DangerousCssFunctionRegex = MyDangerousCssFunctionRegex();
    private static readonly Regex DangerousSchemeRegex = MyDangerousSchemeRegex();
    private static readonly Regex DangerousMarkupRegex = MyDangerousMarkupRegex();
    private static readonly Regex InlineEventHandlerRegex = MyInlineEventHandlerRegex();
    private static readonly Regex WhitespaceControlRegex = MyWhitespaceControlRegex();

    [GeneratedRegex(@"^[a-zA-Z0-9_.\-:]{1,128}$", RegexOptions.Compiled)]
    private static partial Regex MySafeIdentifierRegex();

    [GeneratedRegex(
        @"^#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{4}|[0-9a-fA-F]{6}|[0-9a-fA-F]{8})$",
        RegexOptions.Compiled
    )]
    private static partial Regex MyHexColorRegex();

    [GeneratedRegex(@"\\(?:[0-9a-fA-F]{1,6}\s?|[@a-zA-Z():;{}])", RegexOptions.Compiled)]
    private static partial Regex MyCssEscapeRegex();

    [GeneratedRegex(@"/\*[\s\S]*?\*/", RegexOptions.Compiled)]
    private static partial Regex MyCssCommentRegex();

    [GeneratedRegex(
        @"@(?:import|charset|namespace|font-face|keyframes|supports|document|page)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled
    )]
    private static partial Regex MyDangerousCssDirectiveRegex();

    [GeneratedRegex(
        @"(?:expression|-webkit-image-set|image-set|cross-fade|url)\s*\(|(?:-moz-binding|behavior)\s*:",
        RegexOptions.IgnoreCase | RegexOptions.Compiled
    )]
    private static partial Regex MyDangerousCssFunctionRegex();

    [GeneratedRegex(
        @"(?:javascript|vbscript)\s*:|data\s*:\s*(?:text/html|application/|image/svg\+xml)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled
    )]
    private static partial Regex MyDangerousSchemeRegex();

    [GeneratedRegex(
        @"<\s*/?\s*(?:script|style|iframe|object|embed|svg|meta|link|base|form)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled
    )]
    private static partial Regex MyDangerousMarkupRegex();

    [GeneratedRegex(@"\bon[a-z]{2,}\s*=", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex MyInlineEventHandlerRegex();

    [GeneratedRegex(@"[\s\x00-\x1F]+", RegexOptions.Compiled)]
    private static partial Regex MyWhitespaceControlRegex();

    /// <summary>
    /// Validates and canonicalizes a JSON object branding/configuration payload.
    /// </summary>
    public static SanitizationResult ValidateAndSanitizeObjectJson(
        string? json,
        string fieldName,
        int maxLength = 15000
    )
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new SanitizationResult(true, null, null);
        }

        if (json.Length > maxLength)
        {
            return new SanitizationResult(
                false,
                null,
                $"{fieldName} exceeds maximum allowed length of {maxLength} characters."
            );
        }

        try
        {
            using var doc = JsonDocument.Parse(
                json,
                new JsonDocumentOptions
                {
                    MaxDepth = 16,
                    AllowTrailingCommas = false,
                    CommentHandling = JsonCommentHandling.Disallow,
                }
            );

            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return new SanitizationResult(false, null, $"{fieldName} must be a JSON object.");
            }

            if (!ValidateElement(doc.RootElement, fieldName, null, depth: 1, out var error))
            {
                return new SanitizationResult(false, null, error);
            }

            return new SanitizationResult(true, JsonSerializer.Serialize(doc.RootElement), null);
        }
        catch (JsonException)
        {
            return new SanitizationResult(false, null, $"{fieldName} is not valid JSON.");
        }
    }

    /// <summary>
    /// Validates and canonicalizes a JSON string-array allowlist payload
    /// (e.g., <c>AllowedLayoutsJson</c>, <c>AllowedAdminSettingsJson</c>).
    /// </summary>
    public static SanitizationResult ValidateAndSanitizeStringArrayJson(
        string? json,
        string fieldName,
        int maxLength = 5000
    )
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new SanitizationResult(true, null, null);
        }

        if (json.Length > maxLength)
        {
            return new SanitizationResult(
                false,
                null,
                $"{fieldName} exceeds maximum allowed length of {maxLength} characters."
            );
        }

        try
        {
            using var doc = JsonDocument.Parse(
                json,
                new JsonDocumentOptions
                {
                    MaxDepth = 8,
                    AllowTrailingCommas = false,
                    CommentHandling = JsonCommentHandling.Disallow,
                }
            );

            if (doc.RootElement.ValueKind != JsonValueKind.Array)
            {
                return new SanitizationResult(
                    false,
                    null,
                    $"{fieldName} must be a JSON array of identifiers."
                );
            }

            var items = doc.RootElement.EnumerateArray().ToList();
            if (items.Count > MaxContainerEntries)
            {
                return new SanitizationResult(
                    false,
                    null,
                    $"{fieldName} exceeds the maximum of {MaxContainerEntries} entries."
                );
            }

            foreach (var item in items)
            {
                if (item.ValueKind != JsonValueKind.String)
                {
                    return new SanitizationResult(
                        false,
                        null,
                        $"{fieldName} entries must be non-empty identifier strings."
                    );
                }

                var token = item.GetString();
                if (
                    string.IsNullOrWhiteSpace(token)
                    || ProhibitedKeys.Contains(token)
                    || !SafeIdentifierRegex.IsMatch(token)
                )
                {
                    return new SanitizationResult(
                        false,
                        null,
                        $"{fieldName} contains an invalid identifier '{token}'."
                    );
                }
            }

            return new SanitizationResult(true, JsonSerializer.Serialize(doc.RootElement), null);
        }
        catch (JsonException)
        {
            return new SanitizationResult(false, null, $"{fieldName} is not valid JSON.");
        }
    }
}
