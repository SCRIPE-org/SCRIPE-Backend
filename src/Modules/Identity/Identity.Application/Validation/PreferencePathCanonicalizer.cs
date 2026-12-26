using System.Text.Json;

namespace Identity.Application.Validation;

/// <summary>
/// Canonicalizes logical dotted user-preference allowlist paths (<c>appearance.theme</c>,
/// <c>layout.density</c>, etc.), typed property aliases (<c>themeMode</c>, <c>interfaceDensity</c>),
/// and flat <see cref="DashboardThemeJsonValidator"/> storage keys (<c>theme</c>, <c>spacingSize</c>)
/// so override policy checks and JSON sanitization share a single vocabulary without silently
/// discarding accepted nested updates.
/// </summary>
internal static class PreferencePathCanonicalizer
{
    private readonly record struct PreferencePathMapping(
        string DottedPath,
        string ContainerRoot,
        string NestedChild,
        string FlatKey,
        string TypedAlias
    );

    private static readonly PreferencePathMapping[] Mappings =
    [
        new("appearance.theme", "appearance", "theme", "theme", "themeMode"),
        new("appearance.language", "appearance", "language", "language", "languageCode"),
        new("layout.density", "layout", "density", "spacingSize", "interfaceDensity"),
        new(
            "layout.sidebarCollapsed",
            "layout",
            "sidebarCollapsed",
            "sidebarCollapsed",
            "sidebarCollapsedByDefault"
        ),
        new(
            "accessibility.highContrast",
            "accessibility",
            "highContrast",
            "highContrast",
            "highContrastEnabled"
        ),
        new(
            "accessibility.reducedMotion",
            "accessibility",
            "reducedMotion",
            "reducedMotion",
            "reducedMotionEnabled"
        ),
        new("accessibility.fontSize", "accessibility", "fontSize", "fontSize", "fontSizeScale"),
    ];

    private static readonly HashSet<string> ContainerRoots = new(StringComparer.Ordinal)
    {
        "appearance",
        "layout",
        "accessibility",
    };

    /// <summary>
    /// Adds <paramref name="rawPath"/> plus any canonical dotted/flat/typed aliases to
    /// <paramref name="allowed"/> so allowlists authored in either vocabulary behave symmetrically.
    /// </summary>
    internal static void AddCanonicalAllowlistEntries(string rawPath, HashSet<string> allowed)
    {
        allowed.Add(rawPath);

        foreach (var mapping in Mappings)
        {
            if (
                string.Equals(rawPath, mapping.DottedPath, StringComparison.Ordinal)
                || string.Equals(rawPath, mapping.FlatKey, StringComparison.Ordinal)
                || string.Equals(rawPath, mapping.TypedAlias, StringComparison.Ordinal)
            )
            {
                allowed.Add(mapping.DottedPath);
                allowed.Add(mapping.FlatKey);
                allowed.Add(mapping.TypedAlias);
                return;
            }
        }
    }

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="rootKey"/> is a recognized logical
    /// preference container (<c>appearance</c>, <c>layout</c>, or <c>accessibility</c>).
    /// </summary>
    internal static bool IsLogicalContainerRoot(string rootKey) => ContainerRoots.Contains(rootKey);

    /// <summary>
    /// Maps a nested logical preference key (e.g., <c>appearance</c>.<c>theme</c>) to the flat
    /// storage key retained by <see cref="DashboardThemeJsonValidator"/> (e.g., <c>theme</c>).
    /// </summary>
    internal static bool TryMapLogicalNestedKey(string rootKey, string childKey, out string flatKey)
    {
        foreach (var mapping in Mappings)
        {
            if (
                string.Equals(rootKey, mapping.ContainerRoot, StringComparison.Ordinal)
                && (
                    string.Equals(childKey, mapping.NestedChild, StringComparison.Ordinal)
                    || string.Equals(childKey, mapping.FlatKey, StringComparison.Ordinal)
                    || string.Equals(childKey, mapping.TypedAlias, StringComparison.Ordinal)
                )
            )
            {
                flatKey = mapping.FlatKey;
                return true;
            }
        }

        flatKey = string.Empty;
        return false;
    }

    /// <summary>
    /// Validates and flattens a logical preference container object (<c>appearance</c>,
    /// <c>layout</c>, or <c>accessibility</c>) into canonical top-level <paramref name="sanitized"/>
    /// keys while enforcing prohibited-key, scalar-only, length, and CSS/script checks.
    /// Explicit top-level keys always retain precedence over nested aliases.
    /// </summary>
    internal static void NormalizeLogicalContainer(
        string containerRoot,
        JsonElement containerObj,
        Dictionary<string, JsonElement> sanitized,
        HashSet<string> explicitTopLevelKeys,
        int maxStringValueLength,
        List<string> errors,
        ref string? rejectUnsafeErrors
    )
    {
        foreach (var child in containerObj.EnumerateObject())
        {
            if (
                child.Name.Equals("customCss", StringComparison.OrdinalIgnoreCase)
                || child.Name.Equals("custom_css", StringComparison.OrdinalIgnoreCase)
                || child.Name.Equals("__proto__", StringComparison.OrdinalIgnoreCase)
                || child.Name.Equals("constructor", StringComparison.OrdinalIgnoreCase)
                || child.Name.Equals("prototype", StringComparison.OrdinalIgnoreCase)
                || BrandingJsonSanitizer.ContainsDangerousCssOrScript(child.Name, out _)
            )
            {
                var msg = $"Prohibited nested key rejected: \"{containerRoot}.{child.Name}\"";
                errors.Add(msg);
                rejectUnsafeErrors ??= msg;
                continue;
            }

            if (!TryMapLogicalNestedKey(containerRoot, child.Name, out var flatKey))
            {
                if (
                    child.Value.ValueKind == JsonValueKind.String
                    && BrandingJsonSanitizer.ContainsDangerousCssOrScript(
                        child.Value.GetString(),
                        out var dangerReason
                    )
                )
                {
                    var dangerMsg =
                        $"Unsafe value for \"{containerRoot}.{child.Name}\": {dangerReason}";
                    errors.Add(dangerMsg);
                    rejectUnsafeErrors ??= dangerMsg;
                }
                else
                {
                    errors.Add($"Unknown key stripped: \"{containerRoot}.{child.Name}\"");
                }
                continue;
            }

            if (child.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
            {
                var shapeMsg =
                    $"Logical preference \"{containerRoot}.{child.Name}\" must be a scalar value.";
                errors.Add(shapeMsg);
                rejectUnsafeErrors ??= shapeMsg;
                continue;
            }

            if (child.Value.ValueKind == JsonValueKind.String)
            {
                var strValue = child.Value.GetString();
                if (strValue != null && strValue.Length > maxStringValueLength)
                {
                    var lenMsg =
                        $"Value too long for \"{containerRoot}.{child.Name}\": {strValue.Length} chars (max {maxStringValueLength})";
                    errors.Add(lenMsg);
                    rejectUnsafeErrors ??= lenMsg;
                    continue;
                }

                if (
                    BrandingJsonSanitizer.ContainsDangerousCssOrScript(
                        strValue,
                        out var dangerReason
                    )
                )
                {
                    var dangerMsg =
                        $"Unsafe value for \"{containerRoot}.{child.Name}\": {dangerReason}";
                    errors.Add(dangerMsg);
                    rejectUnsafeErrors ??= dangerMsg;
                    continue;
                }
            }

            if (!explicitTopLevelKeys.Contains(flatKey))
            {
                sanitized.TryAdd(flatKey, child.Value.Clone());
            }
        }
    }
}
