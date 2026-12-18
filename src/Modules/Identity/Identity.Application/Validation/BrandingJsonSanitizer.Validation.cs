using System.Text.Json;
using Identity.Application.Commands.Tenant;

namespace Identity.Application.Validation;

/// <summary>
/// Recursive JSON structural validation and injection detection helpers for <see cref="BrandingJsonSanitizer"/>.
/// </summary>
public static partial class BrandingJsonSanitizer
{
    /// <summary>
    /// Detects CSS injection, script/HTML injection, dangerous URI schemes,
    /// inline event handlers, and CSS backslash escape obfuscation in string values.
    /// </summary>
    internal static bool ContainsDangerousCssOrScript(string? value, out string reason)
    {
        if (string.IsNullOrEmpty(value))
        {
            reason = string.Empty;
            return false;
        }

        if (value.Contains('\0'))
        {
            reason = "Contains a prohibited null byte.";
            return true;
        }

        if (value.Contains('\\', StringComparison.Ordinal) || CssEscapeRegex.IsMatch(value))
        {
            reason = "Contains prohibited CSS escape sequences or backslashes.";
            return true;
        }

        var stripped = CssCommentRegex.Replace(value, string.Empty);
        var collapsed = WhitespaceControlRegex.Replace(stripped, string.Empty);

        foreach (var candidate in new[] { value, stripped, collapsed })
        {
            if (DangerousCssDirectiveRegex.IsMatch(candidate))
            {
                reason = "Contains a prohibited CSS at-rule directive.";
                return true;
            }

            if (DangerousCssFunctionRegex.IsMatch(candidate))
            {
                reason = "Contains a prohibited CSS function or property injection vector.";
                return true;
            }

            if (DangerousSchemeRegex.IsMatch(candidate))
            {
                reason = "Contains a prohibited executable URI scheme.";
                return true;
            }

            if (DangerousMarkupRegex.IsMatch(candidate))
            {
                reason = "Contains prohibited HTML/SVG/script markup.";
                return true;
            }

            if (InlineEventHandlerRegex.IsMatch(candidate))
            {
                reason = "Contains a prohibited inline event handler attribute.";
                return true;
            }
        }

        reason = string.Empty;
        return false;
    }

    /// <summary>
    /// Detects script/HTML markup injection, executable URI schemes, inline event handlers,
    /// and null bytes in plain human-readable display text (such as company names and login copy)
    /// without rejecting ordinary prose that happens to contain CSS-like words.
    /// </summary>
    internal static bool ContainsDangerousDisplayText(string? value, out string reason)
    {
        if (string.IsNullOrEmpty(value))
        {
            reason = string.Empty;
            return false;
        }

        if (value.Contains('\0'))
        {
            reason = "Contains a prohibited null byte.";
            return true;
        }

        var collapsed = WhitespaceControlRegex.Replace(value, string.Empty);

        if (DangerousSchemeRegex.IsMatch(value) || DangerousSchemeRegex.IsMatch(collapsed))
        {
            reason = "Contains a prohibited executable URI scheme.";
            return true;
        }

        if (DangerousMarkupRegex.IsMatch(value) || DangerousMarkupRegex.IsMatch(collapsed))
        {
            reason = "Contains prohibited HTML/SVG/script markup.";
            return true;
        }

        if (InlineEventHandlerRegex.IsMatch(value))
        {
            reason = "Contains a prohibited inline event handler attribute.";
            return true;
        }

        reason = string.Empty;
        return false;
    }

    private static bool ValidateElement(
        JsonElement element,
        string fieldName,
        string? propertyName,
        int depth,
        out string? error,
        bool inTokensSection = false
    )
    {
        if (depth > MaxDepth)
        {
            error = $"{fieldName} exceeds maximum nesting depth of {MaxDepth}.";
            return false;
        }

        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
            {
                var count = 0;
                foreach (var prop in element.EnumerateObject())
                {
                    if (++count > MaxContainerEntries)
                    {
                        error =
                            $"{fieldName} exceeds maximum object property count of {MaxContainerEntries}.";
                        return false;
                    }

                    if (string.IsNullOrWhiteSpace(prop.Name) || prop.Name.Length > MaxKeyLength)
                    {
                        error = $"{fieldName} contains an invalid or oversized property name.";
                        return false;
                    }

                    if (
                        ProhibitedKeys.Contains(prop.Name)
                        || ContainsDangerousCssOrScript(prop.Name, out _)
                        || prop.Name.IndexOfAny(['<', '>', ';', '{', '}']) >= 0
                    )
                    {
                        error = $"{fieldName} contains prohibited property '{prop.Name}'.";
                        return false;
                    }

                    var childInTokens = inTokensSection || IsTokenContainerKey(prop.Name);
                    if (
                        !ValidateElement(
                            prop.Value,
                            fieldName,
                            prop.Name,
                            depth + 1,
                            out error,
                            childInTokens
                        )
                    )
                    {
                        return false;
                    }
                }

                error = null;
                return true;
            }

            case JsonValueKind.Array:
            {
                var count = 0;
                foreach (var item in element.EnumerateArray())
                {
                    if (++count > MaxContainerEntries)
                    {
                        error =
                            $"{fieldName} exceeds maximum array length of {MaxContainerEntries}.";
                        return false;
                    }

                    if (
                        !ValidateElement(
                            item,
                            fieldName,
                            propertyName,
                            depth + 1,
                            out error,
                            inTokensSection
                        )
                    )
                    {
                        return false;
                    }
                }

                error = null;
                return true;
            }

            case JsonValueKind.String:
                return ValidateStringProperty(
                    fieldName,
                    propertyName,
                    element.GetString(),
                    inTokensSection,
                    out error
                );

            case JsonValueKind.Number:
            case JsonValueKind.True:
            case JsonValueKind.False:
            case JsonValueKind.Null:
                error = null;
                return true;

            default:
                error = $"{fieldName} contains an unsupported JSON token.";
                return false;
        }
    }

    private static bool ValidateStringProperty(
        string fieldName,
        string? propertyName,
        string? value,
        bool inTokensSection,
        out string? error
    )
    {
        if (string.IsNullOrEmpty(value))
        {
            error = null;
            return true;
        }

        if (ContainsDangerousCssOrScript(value, out var reason))
        {
            var location = propertyName is null ? fieldName : $"{fieldName}.{propertyName}";
            error = $"{location}: {reason}";
            return false;
        }

        if (propertyName != null && IsUrlKey(propertyName))
        {
            if (!TenantSettingsUrlRules.IsSafePublicUrl(value))
            {
                error =
                    $"{fieldName}.{propertyName} must be a valid HTTPS public URL or safe relative path.";
                return false;
            }
        }

        if (propertyName != null && IsFontFamilyKey(propertyName))
        {
            if (!IsValidFontFamilyValue(value))
            {
                error = $"{fieldName}.{propertyName} must use a governed platform font family.";
                return false;
            }
        }

        if (inTokensSection || (propertyName != null && IsColorOrStyleTokenKey(propertyName)))
        {
            if (value.IndexOfAny([';', '{', '}', '<', '>']) >= 0)
            {
                error = $"{fieldName}.{propertyName} contains prohibited style delimiters.";
                return false;
            }

            if (value.StartsWith('#') && !HexColorRegex.IsMatch(value))
            {
                error =
                    $"{fieldName}.{propertyName} must be a valid hex color (#RGB/#RRGGBB/#RRGGBBAA).";
                return false;
            }
        }

        error = null;
        return true;
    }
}
