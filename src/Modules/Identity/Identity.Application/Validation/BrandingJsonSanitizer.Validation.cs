using System.Text.Json;
using Identity.Application.Commands.Tenant;

namespace Identity.Application.Validation;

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

        if (CssEscapeRegex.IsMatch(value))
        {
            reason = "Contains prohibited CSS escape sequences.";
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

    private static bool ValidateElement(
        JsonElement element,
        string fieldName,
        string? propertyName,
        int depth,
        out string? error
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

                    if (!ValidateElement(prop.Value, fieldName, prop.Name, depth + 1, out error))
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

                    if (!ValidateElement(item, fieldName, propertyName, depth + 1, out error))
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

        if (propertyName != null && IsColorOrStyleTokenKey(propertyName))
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

    private static bool IsUrlKey(string key) =>
        UrlKeyNames.Contains(key)
        || key.EndsWith("Url", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Href", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Src", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Image", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Logo", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Favicon", StringComparison.OrdinalIgnoreCase);

    private static bool IsColorOrStyleTokenKey(string key) =>
        key.EndsWith("Color", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Bg", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Font", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("FontFamily", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Radius", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Shadow", StringComparison.OrdinalIgnoreCase)
        || key.EndsWith("Gradient", StringComparison.OrdinalIgnoreCase);
}
