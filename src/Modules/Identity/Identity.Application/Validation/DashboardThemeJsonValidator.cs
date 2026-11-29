using System.Text.Json;
using System.Text.RegularExpressions;

namespace Identity.Application.Validation;

/// <summary>
/// Server-side validation for DashboardThemeJson blobs.
/// Validates key whitelist, hex color format, and JSON structure.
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

    /// <summary>
    /// Maximum allowed length for string values (prevents payload bombs in text fields like logoText).
    /// </summary>
    private const int MaxStringValueLength = 200;

    /// <summary>
    /// Validates and sanitizes a DashboardThemeJson string.
    /// Returns a sanitized version with only known keys and validated values.
    /// Returns null if the input is null/empty (allowed — means "no dashboard settings").
    /// </summary>
    /// <param name="json">The raw JSON string to validate.</param>
    /// <param name="errors">List of validation errors found (informational, not blocking).</param>
    /// <returns>Sanitized JSON string, or null if input is null/empty.</returns>
    public static string? ValidateAndSanitize(string? json, out List<string> errors)
    {
        errors = [];

        if (string.IsNullOrWhiteSpace(json))
            return null;

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            errors.Add($"Invalid JSON: {ex.Message}");
            return null;
        }

        using (doc)
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                errors.Add("DashboardThemeJson must be a JSON object");
                return null;
            }

            var sanitized = new Dictionary<string, JsonElement>();

            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                // Strip unknown keys
                if (!KnownSettingsKeys.Contains(prop.Name))
                {
                    errors.Add($"Unknown key stripped: \"{prop.Name}\"");
                    continue;
                }

                // Validate hex color values
                if (HexColorKeys.Contains(prop.Name))
                {
                    if (prop.Value.ValueKind == JsonValueKind.String)
                    {
                        var colorValue = prop.Value.GetString() ?? "";
                        // Allow empty string (means "no custom color")
                        if (colorValue.Length > 0 && !HexColorRegex().IsMatch(colorValue))
                        {
                            errors.Add(
                                $"Invalid hex color for \"{prop.Name}\": \"{colorValue}\" (expected #RRGGBB)"
                            );
                            continue; // Strip invalid color
                        }
                    }
                }

                // Validate string length (prevent payload bombs in free-text fields)
                if (prop.Value.ValueKind == JsonValueKind.String)
                {
                    var strValue = prop.Value.GetString();
                    if (strValue != null && strValue.Length > MaxStringValueLength)
                    {
                        errors.Add(
                            $"Value too long for \"{prop.Name}\": {strValue.Length} chars (max {MaxStringValueLength})"
                        );
                        continue; // Strip oversized value
                    }
                }

                // Validate toastDuration range (numeric)
                if (prop.Name == "toastDuration" && prop.Value.ValueKind == JsonValueKind.Number)
                {
                    var duration = prop.Value.GetInt32();
                    if (duration < 500 || duration > 30000)
                    {
                        errors.Add($"toastDuration out of range: {duration} (expected 500-30000)");
                        continue;
                    }
                }

                sanitized[prop.Name] = prop.Value.Clone();
            }

            return JsonSerializer.Serialize(sanitized);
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

    [GeneratedRegex(@"^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexColorRegex();
}
