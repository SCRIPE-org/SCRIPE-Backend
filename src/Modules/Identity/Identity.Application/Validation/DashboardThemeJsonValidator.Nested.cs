using System.Text.Json;
using System.Text.RegularExpressions;

namespace Identity.Application.Validation;

/// <summary>
/// Key allowlist and recursive nested value sanitization helpers for <see cref="DashboardThemeJsonValidator"/>.
/// </summary>
public static partial class DashboardThemeJsonValidator
{
    /// <summary>
    /// All known settings keys from the frontend Settings interface.
    /// Unknown keys are stripped to prevent injection of arbitrary data.
    /// </summary>
    private static readonly HashSet<string> KnownSettingsKeys = new(StringComparer.Ordinal)
    {
        // Color and theme
        "colorTheme",
        "lightBackgroundTheme",
        "darkBackgroundTheme",
        "shadowIntensity",
        "secondaryColorTheme",
        "gradientDirection",
        "lightGradientTheme",
        "darkGradientTheme",
        "customPrimaryColor",
        "customSecondaryColor",
        "customLightBgColor",
        "customDarkBgColor",
        "activePalette",
        "backgroundMode",
        "gradientStartColor",
        "gradientEndColor",
        "layoutTemplate",
        "cardStyle",
        "animationLevel",
        "fontSize",
        "showDetailPanel",
        "borderRadius",
        "sidebarPosition",
        // Component styles
        "headerStyle",
        "sidebarStyle",
        "buttonStyle",
        "navigationStyle",
        "spacingSize",
        "iconStyle",
        "inputStyle",
        "tableStyle",
        "badgeStyle",
        "avatarStyle",
        // Logo
        "logoType",
        "logoAnimation",
        "logoSize",
        "logoText",
        // App controls
        "showBreadcrumbs",
        "showUserAvatar",
        "showNotifications",
        "compactMode",
        "highContrast",
        "reducedMotion",
        "stickyHeader",
        "collapsibleSidebar",
        "showFooter",
        "autoSave",
        "showLogo",
        // Additional component styles
        "formStyle",
        "loadingStyle",
        "tooltipStyle",
        "modalStyle",
        "treeStyle",
        "datePickerStyle",
        "calendarStyle",
        "selectStyle",
        "switchStyle",
        "checkboxStyle",
        "radioStyle",
        // Toast
        "toastStyle",
        "showToastIcons",
        "toastDuration",
        // Hover effects
        "hoverEffectType",
        "hoverEffectIntensity",
        "colorThemeCustomized",
        // Basic prefs (backward compat — present in tenant-level DashboardThemeJson)
        "theme",
        "language",
        "sidebarCollapsed",
        // Dashboard Builder & Overview Layout (M9 + M11 + Overview Customization)
        "greeting",
        "kpiCards",
        "charts",
        "sections",
        "layout",
        "builderCanvas",
        "overviewLayout",
        "widgets",
        "gridRows",
        "enabled",
        "_schemaVersion",
    };

    /// <summary>
    /// Keys that contain hex color values and must match #RRGGBB format.
    /// </summary>
    private static readonly HashSet<string> HexColorKeys = new(StringComparer.Ordinal)
    {
        "customPrimaryColor",
        "customSecondaryColor",
        "customLightBgColor",
        "customDarkBgColor",
        "gradientStartColor",
        "gradientEndColor",
    };

    private static bool ValidateNestedElement(
        JsonElement element,
        string path,
        int depth,
        List<string> errors,
        out string? dangerMessage
    )
    {
        if (depth > MaxNestingDepth)
        {
            dangerMessage = $"{path} exceeds maximum nesting depth of {MaxNestingDepth}.";
            errors.Add(dangerMessage);
            return false;
        }

        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
            {
                var count = 0;
                foreach (var child in element.EnumerateObject())
                {
                    if (++count > MaxNestedEntries)
                    {
                        dangerMessage =
                            $"{path} exceeds maximum nested object entries ({MaxNestedEntries}).";
                        errors.Add(dangerMessage);
                        return false;
                    }

                    if (
                        child.Name.Equals("customCss", StringComparison.OrdinalIgnoreCase)
                        || child.Name.Equals("custom_css", StringComparison.OrdinalIgnoreCase)
                        || child.Name.Equals("__proto__", StringComparison.OrdinalIgnoreCase)
                        || child.Name.Equals("constructor", StringComparison.OrdinalIgnoreCase)
                        || child.Name.Equals("prototype", StringComparison.OrdinalIgnoreCase)
                        || BrandingJsonSanitizer.ContainsDangerousCssOrScript(child.Name, out _)
                        || child.Name.IndexOfAny(['<', '>', ';', '{', '}']) >= 0
                    )
                    {
                        dangerMessage = $"Prohibited nested key \"{path}.{child.Name}\".";
                        errors.Add(dangerMessage);
                        return false;
                    }

                    if (
                        !ValidateNestedElement(
                            child.Value,
                            $"{path}.{child.Name}",
                            depth + 1,
                            errors,
                            out dangerMessage
                        )
                    )
                    {
                        return false;
                    }
                }

                dangerMessage = null;
                return true;
            }

            case JsonValueKind.Array:
            {
                var count = 0;
                foreach (var item in element.EnumerateArray())
                {
                    if (++count > MaxNestedEntries)
                    {
                        dangerMessage =
                            $"{path} exceeds maximum nested array entries ({MaxNestedEntries}).";
                        errors.Add(dangerMessage);
                        return false;
                    }

                    if (
                        !ValidateNestedElement(
                            item,
                            $"{path}[]",
                            depth + 1,
                            errors,
                            out dangerMessage
                        )
                    )
                    {
                        return false;
                    }
                }

                dangerMessage = null;
                return true;
            }

            case JsonValueKind.String:
            {
                var val = element.GetString();
                if (BrandingJsonSanitizer.ContainsDangerousCssOrScript(val, out var reason))
                {
                    dangerMessage = $"Unsafe nested value at \"{path}\": {reason}";
                    errors.Add(dangerMessage);
                    return false;
                }

                if (val != null && val.Length > 2000)
                {
                    dangerMessage = $"Nested string at \"{path}\" exceeds 2000 characters.";
                    errors.Add(dangerMessage);
                    return false;
                }

                dangerMessage = null;
                return true;
            }

            default:
                dangerMessage = null;
                return true;
        }
    }

    /// <summary>
    /// Quick validation — returns true if the JSON is valid (or null/empty).
    /// Does not sanitize.
    /// </summary>
    public static bool IsValid(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return true;

        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.ValueKind == JsonValueKind.Object;
        }
        catch
        {
            return false;
        }
    }

    [GeneratedRegex(@"\A#[0-9a-fA-F]{6}\z")]
    private static partial Regex HexColorRegex();
}
